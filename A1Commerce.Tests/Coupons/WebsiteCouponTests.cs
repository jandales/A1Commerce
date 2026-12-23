using A1Commerce.BusinessLayer.Implementation;
using StoreOrderBusinessLayer = A1Commerce.BusinessLayer.Implementation.Store.OrderBusinessLayer;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Core.Exceptions;
using A1Commerce.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.Tests.Coupons
{
    [Collection(DatabaseCollection.Name)]
    public class WebsiteCouponTests
    {
        private readonly DatabaseFixture _db;

        public WebsiteCouponTests(DatabaseFixture db)
        {
            _db = db;
        }

        private StoreOrderBusinessLayer NewLayer()
        {
            var context = _db.CreateContext();
            var repository = new BaseRepository(context);
            return new StoreOrderBusinessLayer(repository, new TestCurrentUser(null), new OrderStockService(repository), new TestSettings(), new OrderServices(repository, new TestCurrentUser(null), new OrderStockService(repository), new TestSettings()));
        }

        private async Task<int> CustomerAsync()
        {
            await using var context = _db.CreateContext();
            var email = $"coupon-{Guid.NewGuid():N}@test.local";
            var customer = new Customer { Name = "Shopper", Email = email, NormalizedEmail = email.ToUpperInvariant(), PasswordHash = "not-a-real-hash" };
            context.Customers.Add(customer);
            await context.SaveChangesAsync();
            return customer.id;
        }

        private async Task<ShippingMethod> ShippingAsync()
        {
            await using var context = _db.CreateContext();
            var method = new ShippingMethod { Name = $"Courier {Guid.NewGuid():N}", Fee = 50m };
            context.ShippingMethods.Add(method);
            await context.SaveChangesAsync();
            return method;
        }

        private async Task<Product> ProductAsync(decimal price = 100m)
        {
            var product = await _db.CreateProductAsync();
            await using var context = _db.CreateContext();
            await context.Products.Where(p => p.id == product.id).ExecuteUpdateAsync(s => s.SetProperty(p => p.RegularPrice, price).SetProperty(p => p.SalePrice, (decimal?)null));
            context.ProductStocks.Add(new ProductStock { ProductId = product.id, QtyAvailable = 20, Cost = 40m });
            await context.SaveChangesAsync();
            return product;
        }

        private async Task<Coupon> CouponAsync(Action<Coupon>? change = null)
        {
            var coupon = new Coupon { Code = $"W{Guid.NewGuid():N}"[..12].ToUpperInvariant(), Name = "Web", Type = CouponType.Percent, Amount = 10 };
            change?.Invoke(coupon);
            await using var context = _db.CreateContext();
            context.Coupons.Add(coupon);
            await context.SaveChangesAsync();
            return coupon;
        }

        private static OrderRequest Request(int customerId, int shippingMethodId, string? code, PaymentMethod method, int productId, int quantity)
        {
            return new OrderRequest
            {
                CustomerId = customerId,
                ShippingMethodId = shippingMethodId,
                CouponCode = code,
                PaymentMethod = method,
                Address = new OrderAddressDto { FirstName = "Ana", LastName = "Reyes", Email = "ana@test.local", Phone = "0917", Line1 = "1 Main", City = "Manila", Country = "Philippines" },
                Lines = new List<OrderLineDto> { new OrderLineDto { ProductId = productId, Quantity = quantity } }
            };
        }

        private async Task<(int UsageCount, int ActiveUses)> UsesAsync(int couponId)
        {
            await using var context = _db.CreateContext();
            var count = await context.Coupons.Where(c => c.id == couponId).Select(c => c.UsageCount).SingleAsync();
            var active = await context.CouponUsages.CountAsync(u => u.CouponId == couponId && !u.IsCancelled);
            return (count, active);
        }

        [Fact]
        public async Task A_website_order_with_a_coupon_is_discounted_and_counts_one_use()
        {
            var customerId = await CustomerAsync();
            var method = await ShippingAsync();
            var product = await ProductAsync(100m);
            var coupon = await CouponAsync();

            var order = await NewLayer().CreateOrderAsync(Request(customerId, method.id, coupon.Code.ToLowerInvariant(), PaymentMethod.CashOnDelivery, product.id, 2));

            Assert.Equal(coupon.id, order.CouponId);
            Assert.Equal(coupon.Code, order.CouponCode);
            Assert.Equal(20m, order.DiscountAmount);
            Assert.Equal(230m, order.GrossTotal);
            Assert.Equal(230m, order.Payment!.Amount);
            Assert.Equal((1, 1), await UsesAsync(coupon.id));
        }

        [Fact]
        public async Task An_invalid_code_is_refused_on_the_coupon_field_and_nothing_is_saved()
        {
            var customerId = await CustomerAsync();
            var method = await ShippingAsync();
            var product = await ProductAsync(100m);
            var coupon = await CouponAsync(c => c.MinSpend = 500m);

            var error = await Assert.ThrowsAsync<BusinessRuleException>(() => NewLayer().CreateOrderAsync(Request(customerId, method.id, coupon.Code, PaymentMethod.CashOnDelivery, product.id, 1)));

            Assert.True(error.Errors!.ContainsKey(nameof(OrderRequest.CouponCode)));
            await using var context = _db.CreateContext();
            Assert.False(await context.Orders.AnyAsync(o => o.CustomerId == customerId));
            Assert.Equal((0, 0), await UsesAsync(coupon.id));
        }

        [Fact]
        public async Task Cancelling_an_unpaid_paypal_order_gives_the_coupon_use_back_once()
        {
            var customerId = await CustomerAsync();
            var method = await ShippingAsync();
            var product = await ProductAsync(100m);
            var coupon = await CouponAsync(c => c.UsageLimit = 1);

            var order = await NewLayer().CreateOrderAsync(Request(customerId, method.id, coupon.Code, PaymentMethod.PayPal, product.id, 1));
            Assert.Equal((1, 1), await UsesAsync(coupon.id));

            Assert.True(await NewLayer().CancelUnpaidAsync(order.id, "Shopper left PayPal checkout."));
            Assert.False(await NewLayer().CancelUnpaidAsync(order.id, "again"));

            Assert.Equal((0, 0), await UsesAsync(coupon.id));
            var again = await NewLayer().CreateOrderAsync(Request(customerId, method.id, coupon.Code, PaymentMethod.PayPal, product.id, 1));
            Assert.Equal(coupon.id, again.CouponId);
        }

        [Fact]
        public async Task The_check_previews_the_discount_and_the_per_customer_limit()
        {
            var customerId = await CustomerAsync();
            var method = await ShippingAsync();
            var product = await ProductAsync(80m);
            var coupon = await CouponAsync(c =>
            {
                c.Type = CouponType.Amount;
                c.Amount = 15m;
                c.PerCustomerLimit = 1;
            });
            var lines = new List<OrderLineDto> { new OrderLineDto { ProductId = product.id, Quantity = 1 } };

            var before = await NewLayer().CheckCouponAsync(customerId, coupon.Code, lines);
            Assert.True(before.Valid);
            Assert.Equal(15m, before.Discount);
            Assert.Equal(coupon.Code, before.Code);

            await NewLayer().CreateOrderAsync(Request(customerId, method.id, coupon.Code, PaymentMethod.CashOnDelivery, product.id, 1));

            var after = await NewLayer().CheckCouponAsync(customerId, coupon.Code, lines);
            Assert.False(after.Valid);
            Assert.Null(after.Code);
            Assert.Equal(0m, after.Discount);
            Assert.False((await NewLayer().CheckCouponAsync(customerId, "NO-SUCH-CODE", lines)).Valid);
        }
    }
}
