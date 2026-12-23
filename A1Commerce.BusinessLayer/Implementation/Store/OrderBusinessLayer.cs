using A1Commerce.BusinessLayer.Helpers;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.Auth;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Core.Exceptions;
using A1Commerce.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation.Store
{
    public class OrderBusinessLayer : Implementation.OrderBusinessLayer
    {
        public OrderBusinessLayer(IRepository db, ICurrentUser currentUser, IStoreSettings settings, OrderServices orderServices, InventoryServices inventory)
            : base(db, currentUser, settings, orderServices, inventory)
        {
        }

        public async Task<Order> CreateOrderAsync(OrderRequest request)
        {
            request.Channel = OrderChannel.Website;

            return await CreateOrderWithStockAsync(request);
        }

        public async Task<CouponCheckResult> CheckCouponAsync(int customerId, string? code, List<OrderLineDto> lines)
        {
            var quantities = lines
                .GroupBy(l => l.ProductId)
                .ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));

            var ids = quantities.Keys.ToList();
            var prices = await _context.Products
                .AsNoTracking()
                .Where(p => ids.Contains(p.id) && p.IsActive)
                .Select(p => new { p.id, p.RegularPrice, p.SalePrice })
                .ToListAsync();

            var couponLines = prices
                .Select(p => new CouponLine(p.id, OrderMath.LineTotal(quantities[p.id], OrderMath.Round(p.SalePrice ?? p.RegularPrice))))
                .ToList();

            var result = await CouponRules.EvaluateAsync(_context, code, customerId, couponLines);

            return new CouponCheckResult
            {
                Valid = result.Valid,
                Message = result.Message,
                Discount = result.Discount,
                Code = result.Valid ? result.Code : null
            };
        }

        public async Task SetPaymentReferenceAsync(int id, string reference)
        {
            await _context.OrderPayments
                .Where(p => p.OrderId == id && p.Status == PaymentStatus.Awaiting)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Reference, reference)
                    .SetProperty(p => p.intConcurrencyId, p => (int?)((p.intConcurrencyId ?? 0) + 1)));
        }

        public async Task<bool> RecordOnlinePaymentAsync(int id, string reference)
        {
            var now = DateTime.UtcNow;

            var claimed = await _context.OrderPayments
                .Where(p => p.OrderId == id && p.Status == PaymentStatus.Awaiting && p.Order!.Status != OrderStatus.Cancelled)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Status, PaymentStatus.Paid)
                    .SetProperty(p => p.Reference, reference)
                    .SetProperty(p => p.PaidAt, (DateTime?)now)
                    .SetProperty(p => p.RecordedByUserId, (int?)null)
                    .SetProperty(p => p.intConcurrencyId, p => (int?)((p.intConcurrencyId ?? 0) + 1)));

            return claimed > 0;
        }

        public async Task<bool> CancelUnpaidAsync(int id, string note)
        {
            var cancelled = await RetryHelper.RetryOnConflictAsync(_context, async () =>
            {
                return await CancelUnpaidOrderAsync(id, note) ? 1 : 0;
            });

            return cancelled == 1;
        }

        private async Task<bool> CancelUnpaidOrderAsync(int id, string? note)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();

            var now = DateTime.UtcNow;

            var locked = await _context.OrderPayments
                .Where(p => p.OrderId == id && p.Status == PaymentStatus.Awaiting)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.intConcurrencyId, p => (int?)((p.intConcurrencyId ?? 0) + 1)));

            if (locked == 0)
                return false;

            var claimed = await _dbSet
                .Where(o => o.id == id && o.Status == OrderStatus.Confirmed)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(o => o.Status, OrderStatus.Cancelled)
                    .SetProperty(o => o.CancelledAt, (DateTime?)now)
                    .SetProperty(o => o.CancelledByUserId, (int?)null)
                    .SetProperty(o => o.intConcurrencyId, o => (int?)((o.intConcurrencyId ?? 0) + 1)));

            if (claimed == 0)
                return false;

            var order = await _dbSet.Include(o => o.Lines).FirstAsync(o => o.id == id);
            var cancelNote = TextHelper.Clean(note);

            if (cancelNote != null)
                order.Note = string.IsNullOrEmpty(order.Note) ? "Cancelled: " + cancelNote : order.Note + "\nCancelled: " + cancelNote;

            await GiveCouponBackAsync(order);

            await _inventory.RestockAsync(order, cancelNote, null);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return true;
        }
    }
}
