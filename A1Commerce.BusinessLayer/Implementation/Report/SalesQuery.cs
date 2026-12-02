using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Infrastructure;

namespace A1Commerce.BusinessLayer.Implementation
{
    internal static class SalesQuery
    {
        public static IQueryable<Order> Sales(I25DbContext db, ReportRange range)
        {
            var from = range.FromUtc;
            var to = range.ToUtcExclusive;

            return db.Orders.Where(o => o.OrderDate >= from && o.OrderDate < to && o.Status != OrderStatus.Cancelled);
        }

        public static IQueryable<OrderItem> Lines(I25DbContext db, ReportRange range)
        {
            var from = range.FromUtc;
            var to = range.ToUtcExclusive;

            return db.OrderItems.Where(i => i.Order!.OrderDate >= from && i.Order.OrderDate < to && i.Order.Status != OrderStatus.Cancelled);
        }

        public static IQueryable<OrderPayment> Payments(I25DbContext db, ReportRange range)
        {
            var from = range.FromUtc;
            var to = range.ToUtcExclusive;

            return db.OrderPayments.Where(p => p.Order!.OrderDate >= from && p.Order.OrderDate < to && p.Order.Status != OrderStatus.Cancelled);
        }
    }
}
