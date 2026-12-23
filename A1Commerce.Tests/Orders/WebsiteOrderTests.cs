using A1Commerce.BusinessLayer.Implementation;
using StoreOrderBusinessLayer = A1Commerce.BusinessLayer.Implementation.Store.OrderBusinessLayer;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Core.Exceptions;
using A1Commerce.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.Tests.Orders
{
    [Collection(DatabaseCollection.Name)]
    public class WebsiteOrderTests
    {
        private readonly DatabaseFixture _db;

        public WebsiteOrderTests(DatabaseFixture db) => _db = db;

        private StoreOrderBusinessLayer NewLayer()
        {
            var context = _db.CreateContext();
            var repository = new BaseRepository(context);
            return new StoreOrderBusinessLayer(repository, new TestCurrentUser(null), new OrderStockService(repository), new TestSettings(), new OrderServices(repository, new TestCurrentUser(null), new OrderStockService(repository), new TestSettings()));
        }

        private async Task<int> CustomerAsync()
        {
            await using var context = _db.CreateContext();
            var email = $"shopper-{Guid.NewGuid():N}@test.local";
            var customer = new Customer { Name = "Shopper", Email = email, NormalizedEmail = email.ToUpperInvariant(), PasswordHash = "not-a-real-hash" };
            context.Customers.Add(customer);
            await context.SaveChangesAsync();
            return customer.id;
        }

        private async Task<ShippingMethod> ShippingAsync(decimal fee = 75m)
        {
            await using var context = _db.CreateContext();
            var method = new ShippingMethod { Name = $"Courier {Guid.NewGuid():N}", Fee = fee };
            context.ShippingMethods.Add(method);
            await context.SaveChangesAsync();
            return method;
        }

        private async Task<Product> StockedProductAsync(int qty, decimal price = 100m)
        {
            var product = await _db.CreateProductAsync();
            await using var context = _db.CreateContext();
            await context.Products.Where(p => p.id == product.id).ExecuteUpdateAsync(s => s.SetProperty(p => p.RegularPrice, price));
            context.ProductStocks.Add(new ProductStock { ProductId = product.id, QtyAvailable = qty, Cost = 40m });
            await context.SaveChangesAsync();
            return product;
        }

        private async Task<(int ProductId, int Red, int Blue, int Sm, int Xl)> ShirtAsync()
        {
            var product = await _db.CreateProductAsync();
            var unique = Guid.NewGuid().ToString("N")[..8];

            await using var context = _db.CreateContext();
            var color = new Core.Entities.Attribute { Name = $"Color {unique}", Slug = $"color-{unique}" };
            var size = new Core.Entities.Attribute { Name = $"Size {unique}", Slug = $"size-{unique}" };
            context.AddRange(color, size);
            await context.SaveChangesAsync();

            var colorLink = new ProductAttribute
            {
                ProductId = product.id, AttributeId = color.id, DisplayOrder = 1,
                Values = { new ProductAttributeValue { Value = "Red" }, new ProductAttributeValue { Value = "Blue" } }
            };
            var sizeLink = new ProductAttribute
            {
                ProductId = product.id, AttributeId = size.id, DisplayOrder = 2,
                Values = { new ProductAttributeValue { Value = "SM" }, new ProductAttributeValue { Value = "XL" } }
            };
            context.AddRange(colorLink, sizeLink);
            await context.SaveChangesAsync();

            foreach (var c in colorLink.Values)
                foreach (var s in sizeLink.Values)
                    context.ProductStocks.Add(new ProductStock { ProductId = product.id, ProductAttributeId = c.id, ProductAttributeValueId = s.id, QtyAvailable = 4, Cost = 10m });

            await context.SaveChangesAsync();

            return (product.id, colorLink.Values[0].id, colorLink.Values[1].id, sizeLink.Values[0].id, sizeLink.Values[1].id);
        }

        private static OrderRequest Request(int customerId, int shippingMethodId, params OrderLineDto[] lines) => new()
        {
            CustomerId = customerId,
            ShippingMethodId = shippingMethodId,
            PaymentMethod = PaymentMethod.PayPal,
            Address = new OrderAddressDto { FirstName = "Ana", LastName = "Reyes", Email = "ana@test.local", Phone = "0917", Line1 = "1 Main", City = "Manila", Country = "Philippines" },
            Lines = lines.ToList()
        };

        private static OrderLineDto Line(int productId, int quantity, params int[] valueIds) =>
            new() { ProductId = productId, Quantity = quantity, ValueIds = valueIds.ToList() };

        private async Task<int> AvailableAsync(int productId, int? first = null, int? second = null)
        {
            await using var context = _db.CreateContext();
            return await context.ProductStocks
                .Where(s => s.ProductId == productId && s.ProductAttributeId == first && s.ProductAttributeValueId == second)
                .Select(s => s.QtyAvailable)
                .SingleAsync();
        }

        [Fact]
        public async Task A_website_order_has_no_staff_member_charges_the_method_fee_and_awaits_payment()
        {
            var customerId = await CustomerAsync();
            var method = await ShippingAsync(fee: 75m);
            var product = await StockedProductAsync(10, price: 100m);

            var order = await NewLayer().CreateOrderAsync(Request(customerId, method.id, Line(product.id, 2)));

            Assert.Equal(OrderChannel.Website, order.Channel);
            Assert.Equal(OrderStatus.Confirmed, order.Status);
            Assert.Equal(customerId, order.CustomerId);
            Assert.Null(order.CreatedByUserId);
            Assert.Equal(200m, order.Subtotal);
            Assert.Equal(75m, order.ShippingCharge);
            Assert.Equal(275m, order.GrossTotal);
            Assert.Equal(PaymentMethod.PayPal, order.Payment!.Method);
            Assert.Equal(PaymentStatus.Awaiting, order.Payment.Status);
            Assert.Null(order.Payment.RecordedByUserId);
            Assert.Equal(8, await AvailableAsync(product.id));

            await using var check = _db.CreateContext();
            var movement = await check.StockMovements.SingleAsync(m => m.OrderId == order.id);
            Assert.Equal(StockMovementReason.Sold, movement.Reason);
            Assert.Null(movement.UserId);
        }

        [Fact]
        public async Task A_cash_on_delivery_website_order_is_pending_until_delivery()
        {
            var customerId = await CustomerAsync();
            var method = await ShippingAsync(fee: 75m);
            var product = await StockedProductAsync(10, price: 100m);
            var request = Request(customerId, method.id, Line(product.id, 1));
            request.PaymentMethod = PaymentMethod.CashOnDelivery;

            var order = await NewLayer().CreateOrderAsync(request);

            Assert.Equal(OrderChannel.Website, order.Channel);
            Assert.Equal(PaymentMethod.CashOnDelivery, order.Payment!.Method);
            Assert.Equal(PaymentStatus.Pending, order.Payment.Status);
            Assert.Equal(175m, order.Payment.Amount);
            Assert.Equal(9, await AvailableAsync(product.id));
            Assert.False(await NewLayer().CancelUnpaidAsync(order.id, "not an online payment"));
        }

        [Fact]
        public async Task Option_values_are_matched_to_the_variant_in_any_order()
        {
            var customerId = await CustomerAsync();
            var method = await ShippingAsync();
            var shirt = await ShirtAsync();

            var order = await NewLayer().CreateOrderAsync(Request(customerId, method.id, Line(shirt.ProductId, 3, shirt.Xl, shirt.Blue)));

            var line = Assert.Single(order.Lines);
            Assert.Equal(shirt.Blue, line.ProductAttributeId);
            Assert.Equal(shirt.Xl, line.ProductAttributeValueId);
            Assert.Equal(1, await AvailableAsync(shirt.ProductId, shirt.Blue, shirt.Xl));
            Assert.Equal(4, await AvailableAsync(shirt.ProductId, shirt.Red, shirt.Xl));
        }

        [Fact]
        public async Task An_option_value_of_another_product_is_refused()
        {
            var customerId = await CustomerAsync();
            var method = await ShippingAsync();
            var shirt = await ShirtAsync();
            var other = await ShirtAsync();

            await Assert.ThrowsAsync<BusinessRuleException>(() =>
                NewLayer().CreateOrderAsync(Request(customerId, method.id, Line(shirt.ProductId, 1, shirt.Red, other.Sm))));

            Assert.Equal(4, await AvailableAsync(shirt.ProductId, shirt.Red, shirt.Sm));
        }

        [Fact]
        public async Task A_missing_option_is_refused()
        {
            var customerId = await CustomerAsync();
            var method = await ShippingAsync();
            var shirt = await ShirtAsync();

            await Assert.ThrowsAsync<BusinessRuleException>(() =>
                NewLayer().CreateOrderAsync(Request(customerId, method.id, Line(shirt.ProductId, 1, shirt.Red))));
        }

        [Fact]
        public async Task Cancelling_an_unpaid_order_restocks_it_once()
        {
            var customerId = await CustomerAsync();
            var method = await ShippingAsync();
            var product = await StockedProductAsync(5);
            var order = await NewLayer().CreateOrderAsync(Request(customerId, method.id, Line(product.id, 2)));

            Assert.True(await NewLayer().CancelUnpaidAsync(order.id, "PayPal payment was not completed in time."));
            Assert.False(await NewLayer().CancelUnpaidAsync(order.id, "again"));

            Assert.Equal(5, await AvailableAsync(product.id));
            var saved = await NewLayer().GetByIdAsync(order.id);
            Assert.Equal(OrderStatus.Cancelled, saved!.Status);
            Assert.Null(saved.CancelledByUserId);

            Assert.False(await NewLayer().RecordOnlinePaymentAsync(order.id, "CAPTURE-LATE"));
        }

        [Fact]
        public async Task A_paid_order_is_not_cancelled_as_unpaid()
        {
            var customerId = await CustomerAsync();
            var method = await ShippingAsync();
            var product = await StockedProductAsync(5);
            var layer = NewLayer();
            var order = await layer.CreateOrderAsync(Request(customerId, method.id, Line(product.id, 1)));
            await layer.SetPaymentReferenceAsync(order.id, "PAYPAL-ORDER-1");

            Assert.True(await NewLayer().RecordOnlinePaymentAsync(order.id, "CAPTURE-1"));
            Assert.False(await NewLayer().CancelUnpaidAsync(order.id, "too late"));

            var saved = await NewLayer().GetByIdAsync(order.id);
            Assert.Equal(OrderStatus.Confirmed, saved!.Status);
            Assert.Equal(PaymentStatus.Paid, saved.Payment!.Status);
            Assert.Equal(PaymentMethod.PayPal, saved.Payment.Method);
            Assert.Equal("CAPTURE-1", saved.Payment.Reference);
            Assert.NotNull(saved.Payment.PaidAt);
            Assert.Null(saved.Payment.RecordedByUserId);
            Assert.Equal(4, await AvailableAsync(product.id));
        }
    }
}
