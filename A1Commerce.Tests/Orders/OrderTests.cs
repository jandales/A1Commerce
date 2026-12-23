using System.Reflection;
using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.Auth;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Core.Exceptions;
using A1Commerce.Tests.Infrastructure;
using A1Commerce.Web.Controllers;
using A1Commerce.Web.Validator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.Tests.Orders
{
    [Collection(DatabaseCollection.Name)]
    public class OrderTests
    {
        private readonly DatabaseFixture _db;

        public OrderTests(DatabaseFixture db) => _db = db;

        private OrderBusinessLayer NewLayer(out A1Commerce.Infrastructure.I25DbContext context)
        {
            context = _db.CreateContext();
            var repository = new BaseRepository(context);
            return new OrderBusinessLayer(repository, new TestCurrentUser(_db.UserId), new OrderStockService(repository), new TestSettings(), new OrderServices(repository, new TestCurrentUser(_db.UserId), new OrderStockService(repository), new TestSettings()));
        }

        private async Task<ShippingMethod> ShippingAsync(bool isActive = true)
        {
            await using var context = _db.CreateContext();
            var method = new ShippingMethod { Name = $"Ship {Guid.NewGuid():N}", Fee = 50m, IsActive = isActive };
            context.ShippingMethods.Add(method);
            await context.SaveChangesAsync();
            return method;
        }

        private async Task<Product> StockedProductAsync(int qty, decimal price = 100m, decimal? sale = null, bool isActive = true)
        {
            var product = await _db.CreateProductAsync();
            await using var context = _db.CreateContext();
            await context.Products.Where(p => p.id == product.id)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.RegularPrice, price).SetProperty(p => p.SalePrice, sale).SetProperty(p => p.IsActive, isActive));
            context.ProductStocks.Add(new ProductStock { ProductId = product.id, QtyAvailable = qty, Cost = 40m });
            await context.SaveChangesAsync();
            return product;
        }

        private static OrderAddressDto Address() => new()
        {
            FirstName = "Ana", LastName = "Reyes", Phone = "0917", Line1 = "1 Main", City = "Lima", Country = "Peru"
        };

        private static OrderRequest Request(int shippingMethodId, params (int ProductId, int Qty)[] lines) => new()
        {
            Address = Address(),
            ShippingMethodId = shippingMethodId,
            ShippingCharge = 50m,
            Channel = OrderChannel.Facebook,
            PaymentMethod = PaymentMethod.CashOnDelivery,
            PaymentStatus = PaymentStatus.Pending,
            Lines = lines.Select(l => new OrderLineDto { ProductId = l.ProductId, Quantity = l.Qty }).ToList()
        };

        private async Task<int> AvailableAsync(int productId)
        {
            await using var context = _db.CreateContext();
            return await context.ProductStocks.Where(s => s.ProductId == productId).Select(s => s.QtyAvailable).SingleAsync();
        }

        [Fact]
        public async Task Creating_an_order_takes_stock_writes_a_Sold_movement_and_copies_names_and_prices()
        {
            var product = await StockedProductAsync(10, price: 100m, sale: 80m);
            var method = await ShippingAsync();
            var layer = NewLayer(out var context);

            var request = Request(method.id, (product.id, 3));
            request.DiscountType = DiscountType.Percent;
            request.DiscountValue = 10;

            var order = await layer.CreateManualAsync(request);

            Assert.Matches(@"^ORD-\d{6,}$", order.Number);
            Assert.Equal(OrderStatus.Confirmed, order.Status);
            Assert.Equal(OrderChannel.Facebook, order.Channel);
            Assert.Equal(240m, order.Subtotal);
            Assert.Equal(24m, order.DiscountAmount);
            Assert.Equal(266m, order.GrossTotal);
            Assert.Equal(_db.UserId, order.CreatedByUserId);
            Assert.Equal(PaymentStatus.Pending, order.Payment!.Status);
            Assert.Equal(266m, order.Payment.Amount);
            Assert.Equal("Ana", order.Address!.FirstName);

            var line = Assert.Single(order.Lines);
            Assert.Equal(80m, line.UnitPrice);
            Assert.Equal(240m, line.LineTotal);
            Assert.Equal(product.Name, line.ProductName);
            Assert.Equal(40m, line.UnitCost);

            Assert.Equal(7, await AvailableAsync(product.id));

            await using var check = _db.CreateContext();
            var movement = await check.StockMovements.SingleAsync(m => m.OrderId == order.id);
            Assert.Equal(StockMovementReason.Sold, movement.Reason);
            Assert.Equal(-3, movement.AvailableChange);
            Assert.Equal(7, movement.AvailableAfter);
            await context.DisposeAsync();
        }

        [Fact]
        public async Task A_price_change_later_does_not_change_the_order()
        {
            var product = await StockedProductAsync(5, price: 100m);
            var method = await ShippingAsync();
            var layer = NewLayer(out var context);
            var order = await layer.CreateManualAsync(Request(method.id, (product.id, 1)));

            await using (var other = _db.CreateContext())
                await other.Products.Where(p => p.id == product.id).ExecuteUpdateAsync(s => s.SetProperty(p => p.RegularPrice, 999m));

            var saved = await NewLayer(out var read).GetByIdAsync(order.id);
            Assert.Equal(100m, saved!.Lines[0].UnitPrice);
            await context.DisposeAsync();
            await read.DisposeAsync();
        }

        [Fact]
        public async Task Overselling_is_refused_and_changes_nothing()
        {
            var product = await StockedProductAsync(2);
            var method = await ShippingAsync();
            var layer = NewLayer(out var context);

            await Assert.ThrowsAsync<ConflictException>(() => layer.CreateManualAsync(Request(method.id, (product.id, 3))));

            Assert.Equal(2, await AvailableAsync(product.id));
            await using var check = _db.CreateContext();
            Assert.False(await check.OrderItems.AnyAsync(i => i.ProductId == product.id));
            Assert.False(await check.StockMovements.AnyAsync(m => m.ProductId == product.id && m.Reason == StockMovementReason.Sold));
            await context.DisposeAsync();
        }

        [Fact]
        public async Task Repeated_lines_for_one_variant_are_added_together_before_the_stock_check()
        {
            var product = await StockedProductAsync(5);
            var method = await ShippingAsync();
            var layer = NewLayer(out var context);

            await Assert.ThrowsAsync<ConflictException>(() => layer.CreateManualAsync(Request(method.id, (product.id, 3), (product.id, 3))));

            var order = await layer.CreateManualAsync(Request(method.id, (product.id, 2), (product.id, 3)));
            var line = Assert.Single(order.Lines);
            Assert.Equal(5, line.Quantity);
            Assert.Equal(0, await AvailableAsync(product.id));
            await context.DisposeAsync();
        }

        [Fact]
        public async Task Two_staff_selling_the_last_unit_at_once_means_exactly_one_succeeds()
        {
            var product = await StockedProductAsync(1);
            var method = await ShippingAsync();

            async Task<bool> TryAsync()
            {
                var layer = NewLayer(out var context);
                try
                {
                    await layer.CreateManualAsync(Request(method.id, (product.id, 1)));
                    return true;
                }
                catch (ConflictException)
                {
                    return false;
                }
                finally
                {
                    await context.DisposeAsync();
                }
            }

            var results = await Task.WhenAll(TryAsync(), TryAsync());

            Assert.Equal(1, results.Count(r => r));
            Assert.Equal(0, await AvailableAsync(product.id));
        }

        [Fact]
        public async Task Unusable_records_are_refused()
        {
            var product = await StockedProductAsync(5);
            var inactive = await StockedProductAsync(5, isActive: false);
            var active = await ShippingAsync();
            var inactiveMethod = await ShippingAsync(isActive: false);
            var layer = NewLayer(out var context);

            await Assert.ThrowsAsync<BusinessRuleException>(() => layer.CreateManualAsync(Request(active.id, (inactive.id, 1))));
            await Assert.ThrowsAsync<BusinessRuleException>(() => layer.CreateManualAsync(Request(inactiveMethod.id, (product.id, 1))));

            var withCustomer = Request(active.id, (product.id, 1));
            withCustomer.CustomerId = int.MaxValue;
            await Assert.ThrowsAsync<BusinessRuleException>(() => layer.CreateManualAsync(withCustomer));

            Assert.Equal(5, await AvailableAsync(product.id));
            await context.DisposeAsync();
        }

        [Fact]
        public async Task Mark_as_paid_works_once_for_an_order_awaiting_payment()
        {
            var product = await StockedProductAsync(5);
            var method = await ShippingAsync();
            var layer = NewLayer(out var context);

            var request = Request(method.id, (product.id, 1));
            request.PaymentMethod = PaymentMethod.BankTransfer;
            request.PaymentStatus = PaymentStatus.Awaiting;
            var order = await layer.CreateManualAsync(request);

            var paid = await layer.MarkPaidAsync(order.id, new MarkOrderPaidRequest { Method = PaymentMethod.GCash, Reference = " 12345 " });

            Assert.Equal(PaymentStatus.Paid, paid.Payment!.Status);
            Assert.Equal(PaymentMethod.GCash, paid.Payment.Method);
            Assert.Equal("12345", paid.Payment.Reference);
            Assert.NotNull(paid.Payment.PaidAt);

            await Assert.ThrowsAsync<ConflictException>(() => layer.MarkPaidAsync(order.id, new MarkOrderPaidRequest { Method = PaymentMethod.Cash }));
            await Assert.ThrowsAsync<NotFoundException>(() => layer.MarkPaidAsync(int.MaxValue, new MarkOrderPaidRequest { Method = PaymentMethod.Cash }));
            await context.DisposeAsync();
        }

        [Fact]
        public async Task Cancelling_puts_the_units_back_once_and_a_shipped_order_cannot_be_cancelled()
        {
            var product = await StockedProductAsync(5);
            var method = await ShippingAsync();
            var layer = NewLayer(out var context);

            var order = await layer.CreateManualAsync(Request(method.id, (product.id, 2)));
            Assert.Equal(3, await AvailableAsync(product.id));

            var cancelled = await layer.CancelAsync(order.id, new CancelOrderRequest { Note = "Customer changed mind" });

            Assert.Equal(OrderStatus.Cancelled, cancelled.Status);
            Assert.NotNull(cancelled.CancelledAt);
            Assert.Equal(5, await AvailableAsync(product.id));

            await using (var check = _db.CreateContext())
            {
                var restock = await check.StockMovements.SingleAsync(m => m.OrderId == order.id && m.Reason == StockMovementReason.Restocked);
                Assert.Equal(2, restock.AvailableChange);
                Assert.Equal(5, restock.AvailableAfter);
            }

            await Assert.ThrowsAsync<ConflictException>(() => layer.CancelAsync(order.id, new CancelOrderRequest()));
            Assert.Equal(5, await AvailableAsync(product.id));

            var second = await layer.CreateManualAsync(Request(method.id, (product.id, 1)));
            await layer.ShipAsync(second.id);
            await Assert.ThrowsAsync<ConflictException>(() => layer.CancelAsync(second.id, new CancelOrderRequest()));
            await Assert.ThrowsAsync<ConflictException>(() => layer.ShipAsync(second.id));

            Assert.Equal(PaymentStatus.Pending, (await layer.GetByIdAsync(second.id))!.Payment!.Status);

            var delivered = await layer.DeliverAsync(second.id);
            Assert.Equal(OrderStatus.Delivered, delivered.Status);
            Assert.Equal(PaymentStatus.Paid, delivered.Payment!.Status);
            Assert.NotNull(delivered.Payment.PaidAt);
            Assert.Equal(_db.UserId, delivered.Payment.RecordedByUserId);
            await context.DisposeAsync();
        }

        [Fact]
        public async Task Shipping_records_the_courier_and_tracking_number_and_the_courier_cannot_then_be_deleted()
        {
            var product = await StockedProductAsync(5);
            var method = await ShippingAsync();
            Courier courier, inactive;

            await using (var setup = _db.CreateContext())
            {
                courier = new Courier { Name = $"Courier {Guid.NewGuid():N}", TrackingLink = "https://track.example.com/" };
                inactive = new Courier { Name = $"Courier {Guid.NewGuid():N}", IsActive = false };
                setup.Couriers.AddRange(courier, inactive);
                await setup.SaveChangesAsync();
            }

            var layer = NewLayer(out var context);
            var order = await layer.CreateManualAsync(Request(method.id, (product.id, 1)));

            await Assert.ThrowsAsync<BusinessRuleException>(() => layer.ShipAsync(order.id, new ShipOrderRequest { CourierId = inactive.id }));
            Assert.Equal(OrderStatus.Confirmed, (await layer.GetByIdAsync(order.id))!.Status);

            var shipped = await layer.ShipAsync(order.id, new ShipOrderRequest { CourierId = courier.id, TrackingNumber = "  TRK-123 " });

            Assert.Equal(OrderStatus.Shipped, shipped.Status);
            Assert.Equal(courier.id, shipped.CourierId);
            Assert.Equal(courier.Name, shipped.Courier?.Name);
            Assert.Equal("TRK-123", shipped.TrackingNumber);

            var couriers = new CourierBusinessLayer(new BaseRepository(_db.CreateContext()), new TestCurrentUser(_db.UserId));
            var stored = (await couriers.GetByIdAsync(courier.id))!;
            await Assert.ThrowsAsync<ConflictException>(() => couriers.DeleteAsync(stored));

            var unused = (await couriers.GetByIdAsync(inactive.id))!;
            await couriers.DeleteAsync(unused);
            Assert.Null(await couriers.GetByIdAsync(inactive.id));

            await context.DisposeAsync();
        }

        [Fact]
        public async Task Orders_cannot_be_added_changed_or_deleted_through_the_generic_actions()
        {
            var layer = NewLayer(out var context);

            await Assert.ThrowsAsync<BusinessRuleException>(() => layer.AddAsync(new Order()));
            await Assert.ThrowsAsync<BusinessRuleException>(() => layer.UpdateSync(new Order()));
            await Assert.ThrowsAsync<BusinessRuleException>(() => layer.DeleteAsync(new Order()));
            await context.DisposeAsync();
        }

        [Theory]
        [InlineData(DiscountType.Amount, 30, 200, 30)]
        [InlineData(DiscountType.Amount, 500, 200, 200)]
        [InlineData(DiscountType.Percent, 10, 200, 20)]
        [InlineData(DiscountType.Percent, 12.5, 99.99, 12.5)]
        [InlineData(DiscountType.Percent, 150, 200, 200)]
        [InlineData(null, 30, 200, 0)]
        [InlineData(DiscountType.Amount, 0, 200, 0)]
        public void Discount_is_worked_out_and_capped_at_the_subtotal(DiscountType? type, double value, double subtotal, double expected)
        {
            Assert.Equal((decimal)expected, OrderMath.Discount(type, (decimal)value, (decimal)subtotal));
        }

        [Fact]
        public void Gross_is_subtotal_plus_shipping_minus_discount()
        {
            Assert.Equal(266m, OrderMath.Gross(240m, 50m, 24m));
            Assert.Equal(0.01m, OrderMath.Round(0.005m));
        }

        [Fact]
        public void Validator_checks_payment_channel_dates_and_items()
        {
            var validator = new OrderRequestValidator();
            OrderRequest Valid() => Request(1, (1, 1));

            Assert.True(validator.Validate(Valid()).IsValid);

            var website = Valid();
            website.Channel = OrderChannel.Website;
            Assert.False(validator.Validate(website).IsValid);

            var codPaid = Valid();
            codPaid.PaymentMethod = PaymentMethod.CashOnDelivery;
            codPaid.PaymentStatus = PaymentStatus.Paid;
            Assert.False(validator.Validate(codPaid).IsValid);

            var cashPending = Valid();
            cashPending.PaymentMethod = PaymentMethod.Cash;
            cashPending.PaymentStatus = PaymentStatus.Pending;
            Assert.False(validator.Validate(cashPending).IsValid);

            var future = Valid();
            future.OrderDate = DateTime.UtcNow.AddDays(3);
            Assert.False(validator.Validate(future).IsValid);

            var tooOld = Valid();
            tooOld.OrderDate = DateTime.UtcNow.AddDays(-(OrderRequestValidator.MaxBackdateDays + 1));
            Assert.False(validator.Validate(tooOld).IsValid);

            var backdated = Valid();
            backdated.OrderDate = DateTime.UtcNow.AddDays(-5);
            Assert.True(validator.Validate(backdated).IsValid);

            var noItems = Valid();
            noItems.Lines.Clear();
            Assert.False(validator.Validate(noItems).IsValid);

            var zero = Valid();
            zero.Lines[0].Quantity = 0;
            Assert.False(validator.Validate(zero).IsValid);

            var noDiscountType = Valid();
            noDiscountType.DiscountValue = 5;
            Assert.False(validator.Validate(noDiscountType).IsValid);
        }

        [Theory]
        [InlineData(typeof(OrderController))]
        [InlineData(typeof(ShippingMethodController))]
        public void Controller_is_admin_only_and_inherits_the_base_controller(Type controller)
        {
            Assert.Contains(controller.GetCustomAttributes<AuthorizeAttribute>(inherit: true), a => a.Roles == Roles.Admin);
            Assert.Null(controller.GetCustomAttribute<AllowAnonymousAttribute>(inherit: true));
            Assert.DoesNotContain(
                controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly),
                m => m.GetCustomAttribute<AllowAnonymousAttribute>() != null);
            Assert.True(controller.BaseType!.IsGenericType && controller.BaseType.GetGenericTypeDefinition() == typeof(BaseController<>));
        }
    }
}
