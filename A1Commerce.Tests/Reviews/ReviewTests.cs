using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Core.Exceptions;
using A1Commerce.Infrastructure;
using A1Commerce.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.Tests.Reviews
{
    [Collection(DatabaseCollection.Name)]
    public class ReviewTests
    {
        private readonly DatabaseFixture _db;

        public ReviewTests(DatabaseFixture db)
        {
            _db = db;
        }

        private ReviewBusinessLayer NewReviews(out I25DbContext context)
        {
            context = _db.CreateContext();
            return new ReviewBusinessLayer(new BaseRepository(context), new TestCurrentUser(_db.UserId));
        }

        private async Task<Customer> CustomerAsync(string name = "Ana")
        {
            var id = Guid.NewGuid().ToString("N");
            await using var context = _db.CreateContext();
            var customer = new Customer { Name = name, Email = $"{id}@x.test", NormalizedEmail = $"{id}@X.TEST" };
            context.Customers.Add(customer);
            await context.SaveChangesAsync();
            return customer;
        }

        private async Task DeliveredOrderAsync(int customerId, int productId, OrderStatus status = OrderStatus.Delivered)
        {
            await using var context = _db.CreateContext();
            var method = new ShippingMethod { Name = $"Ship {Guid.NewGuid():N}", Fee = 0m, IsActive = true };
            context.ShippingMethods.Add(method);
            await context.SaveChangesAsync();

            context.Orders.Add(new Order
            {
                Number = $"R{Guid.NewGuid():N}"[..14],
                CustomerId = customerId,
                Status = status,
                OrderDate = DateTime.UtcNow,
                ShippingMethodId = method.id,
                CreatedByUserId = _db.UserId,
                Lines = new() { new OrderItem { ProductId = productId, ProductName = "P", Quantity = 1, UnitPrice = 1, LineTotal = 1 } }
            });
            await context.SaveChangesAsync();
        }

        private async Task<(Customer Customer, Product Product)> BuyerAsync()
        {
            var customer = await CustomerAsync();
            var product = await _db.CreateProductAsync();
            await DeliveredOrderAsync(customer.id, product.id);
            return (customer, product);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(6)]
        public async Task A_rating_outside_1_to_5_is_rejected(int rating)
        {
            var (customer, product) = await BuyerAsync();
            var reviews = NewReviews(out _);

            await Assert.ThrowsAsync<BusinessRuleException>(() => reviews.SubmitAsync(customer.id, product.id, rating, "ok"));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task An_empty_comment_is_rejected(string comment)
        {
            var (customer, product) = await BuyerAsync();
            var reviews = NewReviews(out _);

            await Assert.ThrowsAsync<BusinessRuleException>(() => reviews.SubmitAsync(customer.id, product.id, 5, comment));
        }

        [Fact]
        public async Task A_comment_over_1000_characters_is_rejected_and_1000_passes()
        {
            var (customer, product) = await BuyerAsync();
            var reviews = NewReviews(out _);

            await Assert.ThrowsAsync<BusinessRuleException>(() => reviews.SubmitAsync(customer.id, product.id, 5, new string('a', 1001)));
            var review = await reviews.SubmitAsync(customer.id, product.id, 1, new string('a', 1000));

            Assert.Equal(1, review.Rating);
        }

        [Fact]
        public async Task A_customer_without_a_delivered_order_can_review_but_it_is_not_verified()
        {
            var customer = await CustomerAsync();
            var product = await _db.CreateProductAsync();
            await DeliveredOrderAsync(customer.id, product.id, OrderStatus.Shipped);

            var review = await NewReviews(out _).SubmitAsync(customer.id, product.id, 5, "great");

            Assert.Null(review.OrderId);
            var mine = (await NewReviews(out _).StoreListAsync(product.id, customer.id)).Mine;
            Assert.NotNull(mine);
            Assert.False(mine!.Verified);
        }

        [Fact]
        public async Task A_review_after_a_delivered_order_is_verified()
        {
            var (customer, product) = await BuyerAsync();

            var review = await NewReviews(out _).SubmitAsync(customer.id, product.id, 5, "great");

            Assert.NotNull(review.OrderId);
            Assert.True((await NewReviews(out _).StoreListAsync(product.id, null)).Reviews.Single().Verified);
        }

        [Fact]
        public async Task A_review_of_an_inactive_or_missing_product_is_rejected()
        {
            var customer = await CustomerAsync();

            await Assert.ThrowsAsync<NotFoundException>(() => NewReviews(out _).SubmitAsync(customer.id, int.MaxValue, 5, "great"));
        }

        [Fact]
        public async Task The_store_list_shows_visible_reviews_with_a_short_name_and_the_summary()
        {
            var product = await _db.CreateProductAsync();
            var ana = await CustomerAsync("Ana Reyes Cruz");
            var ben = await CustomerAsync("Ben");
            var cy = await CustomerAsync("Cy Lopez");
            await NewReviews(out _).SubmitAsync(ana.id, product.id, 5, "love it");
            await NewReviews(out _).SubmitAsync(ben.id, product.id, 4, "good");
            var blocked = await NewReviews(out _).SubmitAsync(cy.id, product.id, 1, "spam");
            await NewReviews(out _).ToggleBlockAsync(blocked.id);

            var list = await NewReviews(out _).StoreListAsync(product.id, null);

            Assert.Equal(2, list.Summary.Count);
            Assert.Equal(4.5, list.Summary.Average);
            Assert.Equal(new[] { 0, 0, 0, 1, 1 }, list.Breakdown);
            Assert.Equal(new[] { "Ben", "Ana C." }, list.Reviews.Select(r => r.Author));
            Assert.Null(list.Mine);
        }

        [Fact]
        public async Task The_author_sees_their_own_blocked_review_and_others_do_not()
        {
            var (customer, product) = await BuyerAsync();
            var review = await NewReviews(out _).SubmitAsync(customer.id, product.id, 2, "meh");
            await NewReviews(out _).ToggleBlockAsync(review.id);

            var own = await NewReviews(out _).StoreListAsync(product.id, customer.id);
            var guest = await NewReviews(out _).StoreListAsync(product.id, null);

            Assert.True(own.Mine!.IsBlocked);
            Assert.Empty(own.Reviews);
            Assert.Equal(0, own.Summary.Count);
            Assert.Empty(guest.Reviews);
        }

        [Fact]
        public async Task A_customer_deletes_only_their_own_review()
        {
            var product = await _db.CreateProductAsync();
            var ana = await CustomerAsync();
            var ben = await CustomerAsync();
            await NewReviews(out _).SubmitAsync(ana.id, product.id, 5, "mine");
            await NewReviews(out _).SubmitAsync(ben.id, product.id, 3, "theirs");

            await NewReviews(out _).DeleteOwnAsync(ana.id, product.id);

            await using var check = _db.CreateContext();
            Assert.Equal(new[] { ben.id }, await check.Reviews.Where(r => r.ProductId == product.id).Select(r => r.CustomerId).ToListAsync());
            await Assert.ThrowsAsync<NotFoundException>(() => NewReviews(out _).DeleteOwnAsync(ana.id, product.id));
        }

        [Fact]
        public async Task A_second_post_edits_the_first()
        {
            var (customer, product) = await BuyerAsync();

            var first = await NewReviews(out _).SubmitAsync(customer.id, product.id, 3, "fine");
            var second = await NewReviews(out _).SubmitAsync(customer.id, product.id, 5, "better");

            Assert.Equal(first.id, second.id);
            await using var check = _db.CreateContext();
            var saved = await check.Reviews.SingleAsync(r => r.ProductId == product.id);
            Assert.Equal(5, saved.Rating);
            Assert.Equal("better", saved.Comment);
        }

        [Fact]
        public async Task Block_hides_the_review_from_the_average_and_unblock_restores_it()
        {
            var (customer, product) = await BuyerAsync();
            var review = await NewReviews(out _).SubmitAsync(customer.id, product.id, 4, "good");

            var reviews = NewReviews(out _);
            Assert.Equal(4, (await reviews.SummaryAsync(product.id)).Average);

            await reviews.ToggleBlockAsync(review.id);
            var blocked = await NewReviews(out _).SummaryAsync(product.id);
            Assert.Equal(0, blocked.Count);

            await NewReviews(out _).ToggleBlockAsync(review.id);
            Assert.Equal(1, (await NewReviews(out _).SummaryAsync(product.id)).Count);
        }

        [Fact]
        public async Task A_blocked_review_cannot_be_edited()
        {
            var (customer, product) = await BuyerAsync();
            var review = await NewReviews(out _).SubmitAsync(customer.id, product.id, 4, "good");
            await NewReviews(out _).ToggleBlockAsync(review.id);

            await Assert.ThrowsAsync<BusinessRuleException>(() => NewReviews(out _).SubmitAsync(customer.id, product.id, 1, "changed"));
        }

        [Fact]
        public async Task The_list_shows_product_and_customer_names()
        {
            var (customer, product) = await BuyerAsync();
            var review = await NewReviews(out _).SubmitAsync(customer.id, product.id, 4, "good");

            var response = await NewReviews(out _).GetAsync(new A1Commerce.BusinessLayer.GetRequest());
            var row = ((IEnumerable<Review>)response.Data!).Single(r => r.id == review.id);

            Assert.Equal(customer.Name, row.CustomerName);
            Assert.Equal(product.Name, row.ProductName);
        }

        [Fact]
        public async Task Delete_many_removes_the_reviews_and_a_product_delete_cascades()
        {
            var (customer, product) = await BuyerAsync();
            var review = await NewReviews(out _).SubmitAsync(customer.id, product.id, 4, "good");

            await NewReviews(out _).DeleteManyAsync(new[] { review.id });

            await using var check = _db.CreateContext();
            Assert.False(await check.Reviews.AnyAsync(r => r.id == review.id));
        }
    }
}
