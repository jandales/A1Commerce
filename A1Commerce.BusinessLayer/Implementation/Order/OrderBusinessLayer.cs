using A1Commerce.BusinessLayer.Helpers;
using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.Auth;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Core.Exceptions;
using A1Commerce.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation
{
    public class OrderBusinessLayer : BaseBusinessLayer<Order>, IOrderBusinessLayer
    {
        private readonly IStoreSettings _settings;
        private readonly OrderServices _orderServices;
        protected readonly InventoryServices _inventory;

        public OrderBusinessLayer(IRepository db, ICurrentUser currentUser, IStoreSettings settings, OrderServices orderServices, InventoryServices inventory) : base(db, currentUser)
        {
            _settings = settings;
            _orderServices = orderServices;
            _inventory = inventory;
        }

        public override Task AddAsync(Order entity) => throw ManualOnly();

        public override Task UpdateSync(Order entity) => throw ManualOnly();

        public override Task DeleteAsync(Order entity) => throw ManualOnly();

        public override async Task<Order?> GetByIdAsync(int id)
        {
            var order = await _dbSet
                .AsNoTracking()
                .Include(o => o.Lines.OrderBy(l => l.id))
                .Include(o => o.Address)
                .Include(o => o.Payment)
                .Include(o => o.Courier)
                .FirstOrDefaultAsync(o => o.id == id);

            if (order == null)
                return null;

            order.CreatedByName = await _context.Users
                .Where(u => u.id == order.CreatedByUserId)
                .Select(u => u.Name)
                .FirstOrDefaultAsync();

            return order;
        }

        protected override IQueryable<Order> ListQuery() => _dbSet.AsNoTracking().Include(o => o.Address).Include(o => o.Payment);

        public async Task<Order> CreateManualAsync(OrderRequest request)
        {
            return await CreateOrderWithStockAsync(request);
        }

        protected async Task<Order> CreateOrderWithStockAsync(OrderRequest request)
        {
            var id = await RetryHelper.RetryOnConflictAsync(_context, async () =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync();

                var order = await _orderServices.CreateOrderAsync(request);
                await _inventory.DeductStockAsync(order);
                await transaction.CommitAsync();

                return order.id;
            });

            return (await GetByIdAsync(id))!;
        }

        public async Task<Order> MarkPaidAsync(int id, MarkOrderPaidRequest request)
        {
            var userId = _currentUser.Id!.Value;
            var now = DateTime.UtcNow;
            var reference = string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim();

            if (!(await _settings.GetAsync()).IsPaymentEnabled(request.Method))
                throw PaymentMethodOff(nameof(MarkOrderPaidRequest.Method));

            var claimed = await _context.OrderPayments
                .Where(p => p.OrderId == id && p.Status == PaymentStatus.Awaiting && p.Order!.Status != OrderStatus.Cancelled)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Status, PaymentStatus.Paid)
                    .SetProperty(p => p.Method, request.Method)
                    .SetProperty(p => p.Reference, reference)
                    .SetProperty(p => p.PaidAt, (DateTime?)now)
                    .SetProperty(p => p.RecordedByUserId, (int?)userId)
                    .SetProperty(p => p.intConcurrencyId, p => (int?)((p.intConcurrencyId ?? 0) + 1)));

            if (claimed == 0)
            {
                throw await _dbSet.AnyAsync(o => o.id == id)
                    ? new ConflictException("This order is not waiting for payment.").WithKey("orders.not_awaiting_payment")
                    : NotFoundException.ForEntity(nameof(Order));
            }

            return (await GetByIdAsync(id))!;
        }

        public async Task<Order> ShipAsync(int id, ShipOrderRequest? request = null)
        {
            var courierId = request?.CourierId;
            var tracking = TextHelper.Clean(request?.TrackingNumber);

            if (courierId is int cid && !await _context.Couriers.AnyAsync(c => c.id == cid && c.IsActive))
            {
                throw new BusinessRuleException("The courier does not exist or is inactive.",
                        new Dictionary<string, string[]> { [nameof(ShipOrderRequest.CourierId)] = new[] { "The courier does not exist or is inactive." } })
                    .WithKey("orders.courier_unusable");
            }

            var claimed = await _dbSet
                .Where(o => o.id == id && o.Status == OrderStatus.Confirmed)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(o => o.Status, OrderStatus.Shipped)
                    .SetProperty(o => o.CourierId, courierId)
                    .SetProperty(o => o.TrackingNumber, tracking)
                    .SetProperty(o => o.intConcurrencyId, o => (int?)((o.intConcurrencyId ?? 0) + 1)));

            if (claimed == 0)
            {
                throw await _dbSet.AnyAsync(o => o.id == id)
                    ? new ConflictException("Only a confirmed order can be shipped.").WithKey("orders.not_confirmed")
                    : NotFoundException.ForEntity(nameof(Order));
            }

            return (await GetByIdAsync(id))!;
        }
               
        public async Task<Order> DeliverAsync(int id)
        {
            var userId = _currentUser.Id!.Value;
            var now = DateTime.UtcNow;

            await using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                await MoveAsync(id, OrderStatus.Shipped, OrderStatus.Delivered, "orders.not_shipped", "Only a shipped order can be delivered.");

                await _context.OrderPayments
                    .Where(p => p.OrderId == id && p.Method == PaymentMethod.CashOnDelivery && p.Status == PaymentStatus.Pending)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(p => p.Status, PaymentStatus.Paid)
                        .SetProperty(p => p.PaidAt, (DateTime?)now)
                        .SetProperty(p => p.RecordedByUserId, (int?)userId)
                        .SetProperty(p => p.intConcurrencyId, p => (int?)((p.intConcurrencyId ?? 0) + 1)));

                await transaction.CommitAsync();
            }

            return (await GetByIdAsync(id))!;
        }

        public async Task<Order> CancelAsync(int id, CancelOrderRequest request)
        {
            var userId = _currentUser.Id!.Value;

            await RetryHelper.RetryOnConflictAsync(_context, async () =>
            {
                await CancelOrder(id, request, userId);
                return id;
            });

            return (await GetByIdAsync(id))!;
        }

        private async Task MoveAsync(int id, OrderStatus from, OrderStatus to, string key, string message)
        {
            var claimed = await _dbSet
                .Where(o => o.id == id && o.Status == from)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(o => o.Status, to)
                    .SetProperty(o => o.intConcurrencyId, o => (int?)((o.intConcurrencyId ?? 0) + 1)));

            if (claimed == 0)
            {
                throw await _dbSet.AnyAsync(o => o.id == id)
                    ? new ConflictException(message).WithKey(key)
                    : NotFoundException.ForEntity(nameof(Order));
            }
        }

        private async Task CancelOrder(int id, CancelOrderRequest request, int userId)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();

            var now = DateTime.UtcNow;

            var claimed = await _dbSet
                .Where(o => o.id == id && o.Status == OrderStatus.Confirmed)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(o => o.Status, OrderStatus.Cancelled)
                    .SetProperty(o => o.CancelledAt, (DateTime?)now)
                    .SetProperty(o => o.CancelledByUserId, (int?)userId)
                    .SetProperty(o => o.intConcurrencyId, o => (int?)((o.intConcurrencyId ?? 0) + 1)));

            if (claimed == 0)
            {
                throw await _dbSet.AnyAsync(o => o.id == id)
                    ? new ConflictException("Only a confirmed order can be cancelled.").WithKey("orders.not_cancellable")
                    : NotFoundException.ForEntity(nameof(Order));
            }

            var order = await _dbSet.Include(o => o.Lines).FirstAsync(o => o.id == id);
            var cancelNote = TextHelper.Clean(request.Note);

            if (cancelNote != null)
                order.Note = string.IsNullOrEmpty(order.Note) ? "Cancelled: " + cancelNote : order.Note + "\nCancelled: " + cancelNote;

            await GiveCouponBackAsync(order);

            await _inventory.RestockAsync(order, cancelNote, userId);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }

        protected async Task GiveCouponBackAsync(Order order)
        {
            if (order.CouponId is not int couponId)
                return;

            var usage = await _context.CouponUsages.FirstOrDefaultAsync(u => u.OrderId == order.id && !u.IsCancelled);

            if (usage == null)
                return;

            usage.IsCancelled = true;

            var coupon = await _context.Coupons.FirstAsync(c => c.id == couponId);

            if (coupon.UsageCount > 0)
                coupon.UsageCount--;
        }

        private static BusinessRuleException PaymentMethodOff(string field) =>
            (BusinessRuleException)new BusinessRuleException("This payment method is turned off in Settings.", new Dictionary<string, string[]> { [field] = new[] { "This payment method is turned off in Settings." } })
                .WithKey("orders.payment_method_off");

        private static BusinessRuleException ManualOnly() =>
            (BusinessRuleException)new BusinessRuleException("Orders are created with POST /api/Order/manual and changed with the order actions.").WithKey("orders.manual_only");
    }
}
