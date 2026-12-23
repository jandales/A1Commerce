using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Core.Exceptions;
using A1Commerce.Infrastructure;
using A1Commerce.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.Tests.Coupons
{
    [Collection(DatabaseCollection.Name)]
    public class CouponTests
    {
        private readonly DatabaseFixture _db;

        public CouponTests(DatabaseFixture db)
        {
            _db = db;
        }

        private OrderBusinessLayer NewOrders(out I25DbContext context)
        {
            context = _db.CreateContext();
            var repository = new BaseRepository(context);
            return new OrderBusinessLayer(repository, new TestCurrentUser(_db.UserId), new OrderStockService(repository), new TestSettings(), new OrderServices(repository, new TestCurrentUser(_db.UserId), new OrderStockService(repository), new TestSettings()));
        }

        private async Task<Product> ProductAsync(decimal price = 100m)
        {
            var product = await _db.CreateProductAsync();
            await using var context = _db.CreateContext();
            await context.Products.Where(p => p.id == product.id).ExecuteUpdateAsync(s => s.SetProperty(p => p.RegularPrice, price).SetProperty(p => p.SalePrice, (decimal?)null));
            context.ProductStocks.Add(new ProductStock { ProductId = product.id, QtyAvailable = 50, Cost = 10m });
            await context.SaveChangesAsync();
            return product;
        }

        private async Task<ShippingMethod> ShippingAsync()
        {
            await using var context = _db.CreateContext();
            var method = new ShippingMethod { Name = $"Ship {Guid.NewGuid():N}", Fee = 0m, IsActive = true };
            context.ShippingMethods.Add(method);
            await context.SaveChangesAsync();
            return method;
        }

        private async Task<Coupon> CouponAsync(Action<Coupon>? change = null)
        {
            var coupon = new Coupon { Code = $"C{Guid.NewGuid():N}"[..12].ToUpperInvariant(), Name = "Test", Type = CouponType.Percent, Amount = 10 };
            change?.Invoke(coupon);
            await using var context = _db.CreateContext();
            context.Coupons.Add(coupon);
            await context.SaveChangesAsync();
            return coupon;
        }

        private static OrderRequest Request(int shippingMethodId, string? code, params (int ProductId, int Qty)[] lines)
        {
            return new OrderRequest
            {
                Address = new OrderAddressDto { FirstName = "Ana", LastName = "Reyes", Phone = "0917", Line1 = "1 Main", City = "Lima", Country = "Peru" },
                ShippingMethodId = shippingMethodId,
                Channel = OrderChannel.Facebook,
                CouponCode = code,
                PaymentMethod = PaymentMethod.CashOnDelivery,
                PaymentStatus = PaymentStatus.Pending,
                Lines = lines.Select(l => new OrderLineDto { ProductId = l.ProductId, Quantity = l.Qty }).ToList()
            };
        }

        private async Task<CouponResult> CheckAsync(string code, params (int ProductId, decimal Total)[] lines)
        {
            await using var context = _db.CreateContext();
            return await CouponRules.EvaluateAsync(context, code, null, lines.Select(l => new CouponLine(l.ProductId, l.Total)).ToList());
        }

        [Fact]
        public async Task A_coupon_takes_money_off_the_order_and_counts_one_use()
        {
            var product = await ProductAsync(100m);
            var method = await ShippingAsync();
            var coupon = await CouponAsync();
            var orders = NewOrders(out var context);

            var order = await orders.CreateManualAsync(Request(method.id, coupon.Code.ToLowerInvariant(), (product.id, 2)));

            Assert.Equal(20m, order.DiscountAmount);
            Assert.Equal(180m, order.GrossTotal);
            Assert.Equal(coupon.id, order.CouponId);
            Assert.Equal(coupon.Code, order.CouponCode);
            Assert.Null(order.DiscountType);

            await using var check = _db.CreateContext();
            Assert.Equal(1, (await check.Coupons.SingleAsync(c => c.id == coupon.id)).UsageCount);
            var usage = await check.CouponUsages.SingleAsync(u => u.OrderId == order.id);
            Assert.Equal(20m, usage.Amount);
            await context.DisposeAsync();
        }

        [Fact]
        public async Task Cancelling_the_order_gives_the_use_back_once()
        {
            var product = await ProductAsync();
            var method = await ShippingAsync();
            var coupon = await CouponAsync();
            var orders = NewOrders(out var context);
            var order = await orders.CreateManualAsync(Request(method.id, coupon.Code, (product.id, 1)));

            await orders.CancelAsync(order.id, new CancelOrderRequest());
            await Assert.ThrowsAsync<ConflictException>(() => orders.CancelAsync(order.id, new CancelOrderRequest()));

            await using var check = _db.CreateContext();
            Assert.Equal(0, (await check.Coupons.SingleAsync(c => c.id == coupon.id)).UsageCount);
            Assert.True((await check.CouponUsages.SingleAsync(u => u.OrderId == order.id)).IsCancelled);
            await context.DisposeAsync();
        }

        [Fact]
        public async Task The_last_use_goes_to_one_order_only()
        {
            var product = await ProductAsync();
            var method = await ShippingAsync();
            var coupon = await CouponAsync(c => c.UsageLimit = 1);
            var orders = NewOrders(out var context);

            await orders.CreateManualAsync(Request(method.id, coupon.Code, (product.id, 1)));
            var error = await Assert.ThrowsAsync<BusinessRuleException>(() => orders.CreateManualAsync(Request(method.id, coupon.Code, (product.id, 1))));

            Assert.Contains("usage limit", error.Errors[nameof(OrderRequest.CouponCode)][0]);
            await context.DisposeAsync();
        }

        [Fact]
        public async Task A_coupon_and_a_manual_discount_together_are_refused()
        {
            var product = await ProductAsync();
            var method = await ShippingAsync();
            var coupon = await CouponAsync();
            var orders = NewOrders(out var context);
            var request = Request(method.id, coupon.Code, (product.id, 1));
            request.DiscountType = DiscountType.Amount;
            request.DiscountValue = 5;

            await Assert.ThrowsAsync<BusinessRuleException>(() => orders.CreateManualAsync(request));
            await context.DisposeAsync();
        }

        [Fact]
        public async Task Each_rule_fails_with_its_own_message_and_passes_at_the_boundary()
        {
            var product = await ProductAsync();
            var other = await ProductAsync();

            Assert.Equal("Coupon not found.", (await CheckAsync("NOPE-NOT-HERE", (product.id, 100m))).Message);

            var off = await CouponAsync(c => c.IsActive = false);
            Assert.Equal("This coupon is not active.", (await CheckAsync(off.Code, (product.id, 100m))).Message);

            var future = await CouponAsync(c => c.StartsAt = DateTime.UtcNow.AddDays(1));
            Assert.Equal("This coupon is not valid yet.", (await CheckAsync(future.Code, (product.id, 100m))).Message);

            var old = await CouponAsync(c => c.ExpiresAt = DateTime.UtcNow.AddDays(-1));
            Assert.Equal("This coupon has expired.", (await CheckAsync(old.Code, (product.id, 100m))).Message);

            var spend = await CouponAsync(c => c.MinSpend = 100m);
            Assert.False((await CheckAsync(spend.Code, (product.id, 99.99m))).Valid);
            Assert.True((await CheckAsync(spend.Code, (product.id, 100m))).Valid);

            var only = await CouponAsync(c => c.Products = new List<CouponProduct> { new() { ProductId = product.id } });
            Assert.False((await CheckAsync(only.Code, (other.id, 100m))).Valid);
            var mixed = await CheckAsync(only.Code, (product.id, 100m), (other.id, 900m));
            Assert.Equal(10m, mixed.Discount);

            var excluded = await CouponAsync(c => c.Products = new List<CouponProduct> { new() { ProductId = other.id, Exclude = true } });
            Assert.Equal(10m, (await CheckAsync(excluded.Code, (product.id, 100m), (other.id, 900m))).Discount);
        }

        [Fact]
        public async Task The_discount_is_capped_by_the_maximum_and_by_the_eligible_total()
        {
            var product = await ProductAsync();
            var capped = await CouponAsync(c => c.MaxDiscount = 5m);
            Assert.Equal(5m, (await CheckAsync(capped.Code, (product.id, 1000m))).Discount);

            var fixedOff = await CouponAsync(c => { c.Type = CouponType.Amount; c.Amount = 500m; });
            Assert.Equal(200m, (await CheckAsync(fixedOff.Code, (product.id, 200m))).Discount);
        }

        [Fact]
        public async Task A_used_coupon_cannot_be_deleted()
        {
            var product = await ProductAsync();
            var method = await ShippingAsync();
            var coupon = await CouponAsync();
            var orders = NewOrders(out var context);
            await orders.CreateManualAsync(Request(method.id, coupon.Code, (product.id, 1)));

            var layer = new CouponBusinessLayer(new BaseRepository(_db.CreateContext()), new TestCurrentUser(_db.UserId));
            await Assert.ThrowsAsync<ConflictException>(() => layer.DeleteAsync(new Coupon { id = coupon.id }));
            await context.DisposeAsync();
        }
    }
}
