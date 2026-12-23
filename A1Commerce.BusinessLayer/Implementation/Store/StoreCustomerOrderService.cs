using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.Enums;
using A1Commerce.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation.Store
{
    public sealed record CustomerOrderLine(int ProductId, string ProductName, string? VariantName, int Quantity, decimal UnitPrice, decimal LineTotal);

    public sealed record CustomerOrderSummary(
        int Id,
        string Number,
        DateTime OrderDate,
        string Status,
        string? PaymentMethod,
        string? PaymentStatus,
        string? ShippingMethod,
        decimal Subtotal,
        decimal ShippingCharge,
        decimal DiscountAmount,
        string? CouponCode,
        decimal Total,
        string Currency,
        List<CustomerOrderLine> Lines);

    public sealed class StoreCustomerOrderService
    {
        private readonly I25DbContext _db;
        private readonly IStoreSettings _settings;

        public StoreCustomerOrderService(I25DbContext db, IStoreSettings settings)
        {
            _db = db;
            _settings = settings;
        }

        public async Task<List<CustomerOrderSummary>> ListAsync(int customerId, CancellationToken cancellationToken)
        {
            var currency = (await _settings.GetAsync()).CurrencyCode;

            var orders = await _db.Orders
                .AsNoTracking()
                .AsSplitQuery()
                .Include(o => o.Lines)
                .Include(o => o.Payment)
                .Include(o => o.ShippingMethod)
                .Where(o => o.CustomerId == customerId)
                .Where(o => o.Payment == null
                    || o.Payment.Method != PaymentMethod.PayPal
                    || o.Payment.Status == PaymentStatus.Paid
                    || o.Payment.Status == PaymentStatus.PartiallyRefunded
                    || o.Payment.Status == PaymentStatus.Refunded)
                .OrderByDescending(o => o.OrderDate)
                .ThenByDescending(o => o.id)
                .ToListAsync(cancellationToken);

            return orders.Select(o => new CustomerOrderSummary(
                o.id,
                o.Number,
                o.OrderDate,
                o.Status.ToString().ToLowerInvariant(),
                o.Payment?.Method.ToString(),
                o.Payment?.Status.ToString().ToLowerInvariant(),
                o.ShippingMethod?.Name,
                o.Subtotal,
                o.ShippingCharge,
                o.DiscountAmount,
                o.CouponCode,
                o.GrossTotal,
                currency,
                o.Lines
                    .OrderBy(l => l.id)
                    .Select(l => new CustomerOrderLine(l.ProductId, l.ProductName, l.VariantName, l.Quantity, l.UnitPrice, l.LineTotal))
                    .ToList()))
                .ToList();
        }
    }
}
