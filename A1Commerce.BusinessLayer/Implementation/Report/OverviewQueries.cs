using System.Globalization;
using System.Text.Json;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Enums;
using A1Commerce.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation
{
    internal sealed class OverviewQueries
    {
        private readonly I25DbContext _db;

        public OverviewQueries(I25DbContext db)
        {
            _db = db;
        }

        public async Task<ReportSummaryDto> SummaryAsync(ReportRange range)
        {
            var orders = await SalesQuery.Sales(_db, range)
                .GroupBy(o => 1)
                .Select(g => new { Orders = g.Count(), Net = g.Sum(o => o.GrossTotal), Discounts = g.Sum(o => o.DiscountAmount), Shipping = g.Sum(o => o.ShippingCharge) })
                .FirstOrDefaultAsync();

            var lines = await SalesQuery.Lines(_db, range)
                .GroupBy(i => 1)
                .Select(g => new
                {
                    Units = g.Sum(i => i.Quantity),
                    Items = g.Sum(i => i.LineTotal),
                    Cost = g.Sum(i => i.UnitCost != null ? i.Quantity * i.UnitCost.Value : 0m),
                    Costed = g.Sum(i => i.UnitCost != null ? i.LineTotal : 0m)
                })
                .FirstOrDefaultAsync();

            var net = ReportMath.Round(orders?.Net ?? 0m);
            var count = orders?.Orders ?? 0;
            var items = ReportMath.Round(lines?.Items ?? 0m);
            var costed = lines?.Costed ?? 0m;

            return new ReportSummaryDto
            {
                Orders = count,
                Units = lines?.Units ?? 0,
                ItemSales = items,
                Discounts = ReportMath.Round(orders?.Discounts ?? 0m),
                Shipping = ReportMath.Round(orders?.Shipping ?? 0m),
                NetSales = net,
                AverageOrderValue = count > 0 ? ReportMath.Round(net / count) : 0m,
                CostOfGoods = ReportMath.Round(lines?.Cost ?? 0m),
                Margin = costed > 0 ? ReportMath.Round(costed - (lines?.Cost ?? 0m)) : null,
                CostCoverage = ReportMath.Percent(costed, items)
            };
        }

        public async Task<List<SeriesPointDto>> SeriesAsync(ReportRange range)
        {
            var buckets = range.Buckets();
            var format = "yyyy-MM-ddTHH:mm:ss";
            var json = JsonSerializer.Serialize(buckets.Select(b => new
            {
                key = b.Key,
                from = b.FromUtc.ToString(format, CultureInfo.InvariantCulture),
                to = b.ToUtc.ToString(format, CultureInfo.InvariantCulture)
            }));

            var sql = "SELECT b.[Key] AS [Key], CAST(COALESCE(SUM(o.GrossTotal), 0) AS decimal(18,2)) AS [NetSales], COUNT(o.id) AS [Orders] "
                + "FROM OPENJSON({0}) WITH ([Key] nvarchar(20) '$.key', [From] datetime2 '$.from', [To] datetime2 '$.to') AS b "
                + "LEFT JOIN Orders o ON o.OrderDate >= b.[From] AND o.OrderDate < b.[To] AND o.Status <> " + (int)OrderStatus.Cancelled + " "
                + "GROUP BY b.[Key]";

            var rows = (await _db.Database.SqlQueryRaw<SeriesRow>(sql, json).ToListAsync()).ToDictionary(r => r.Key);

            return buckets.Select(b =>
            {
                rows.TryGetValue(b.Key, out var row);
                return new SeriesPointDto { Key = b.Key, Label = b.Label, NetSales = row?.NetSales ?? 0m, Orders = row?.Orders ?? 0 };
            }).ToList();
        }

        public async Task<CodDueDto> CodDueAsync(ReportRange? range)
        {
            var payments = range == null
                ? _db.OrderPayments.Where(p => p.Order!.Status != OrderStatus.Cancelled)
                : SalesQuery.Payments(_db, range);

            var rows = await payments
                .Where(p => p.Method == PaymentMethod.CashOnDelivery && p.Status == PaymentStatus.Pending)
                .GroupBy(p => p.Order!.Status == OrderStatus.Confirmed ? 0 : 1)
                .Select(g => new { Key = g.Key, Count = g.Count(), Amount = g.Sum(p => p.Amount) })
                .ToListAsync();

            var notShipped = rows.FirstOrDefault(r => r.Key == 0);
            var shipped = rows.FirstOrDefault(r => r.Key == 1);

            return new CodDueDto
            {
                NotShipped = new CountAmountDto { Count = notShipped?.Count ?? 0, Amount = ReportMath.Round(notShipped?.Amount ?? 0m) },
                Shipped = new CountAmountDto { Count = shipped?.Count ?? 0, Amount = ReportMath.Round(shipped?.Amount ?? 0m) }
            };
        }
    }
}
