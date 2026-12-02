using A1Commerce.Core.DTO;
using A1Commerce.Core.Enums;
using A1Commerce.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation
{
    internal sealed class SalesBreakdownQueries
    {
        private readonly I25DbContext _db;

        public SalesBreakdownQueries(I25DbContext db)
        {
            _db = db;
        }

        public async Task<ReportPaymentsDto> PaymentsAsync(ReportRange range)
        {
            var rows = await SalesQuery.Payments(_db, range)
                .GroupBy(p => p.Method)
                .Select(g => new { Method = g.Key, Orders = g.Count(), Net = g.Sum(p => p.Order!.GrossTotal) })
                .ToListAsync();

            var cod = await SalesQuery.Payments(_db, range)
                .Where(p => (p.Method == PaymentMethod.CashOnDelivery && (p.Status == PaymentStatus.Paid || p.Status == PaymentStatus.Pending)) || p.Status == PaymentStatus.Awaiting)
                .GroupBy(p => new { p.Status, IsCod = p.Method == PaymentMethod.CashOnDelivery, Shipped = p.Order!.Status != OrderStatus.Confirmed })
                .Select(g => new CodRow { Status = g.Key.Status, IsCod = g.Key.IsCod, Shipped = g.Key.Shipped, Count = g.Count(), Amount = g.Sum(p => p.Amount) })
                .ToListAsync();

            CountAmountDto Fold(Func<CodRow, bool> match)
            {
                var picked = cod.Where(c => match(c)).ToList();
                return new CountAmountDto { Count = picked.Sum(c => c.Count), Amount = ReportMath.Round(picked.Sum(c => c.Amount)) };
            }

            return new ReportPaymentsDto
            {
                Rows = Group(rows.Select(r => (ReportLabels.Payment(r.Method), r.Orders, r.Net))),
                Cod = new ReportCodSplitDto
                {
                    Collected = Fold(c => c.IsCod && c.Status == PaymentStatus.Paid),
                    DueShipped = Fold(c => c.IsCod && c.Status == PaymentStatus.Pending && c.Shipped),
                    DueNotShipped = Fold(c => c.IsCod && c.Status == PaymentStatus.Pending && !c.Shipped),
                    Awaiting = Fold(c => !c.IsCod && c.Status == PaymentStatus.Awaiting)
                }
            };
        }

        public async Task<List<ReportGroupRowDto>> ChannelsAsync(ReportRange range)
        {
            var rows = await SalesQuery.Sales(_db, range)
                .GroupBy(o => o.Channel)
                .Select(g => new { Channel = g.Key, Orders = g.Count(), Net = g.Sum(o => o.GrossTotal) })
                .ToListAsync();

            return Group(rows.Select(r => (ReportLabels.Channel(r.Channel), r.Orders, r.Net)));
        }

        public async Task<ReportCustomersDto> CustomersAsync(ReportRange range, int? limit)
        {
            var from = range.FromUtc;
            var to = range.ToUtcExclusive;

            var perCustomer = SalesQuery.Sales(_db, range)
                .Where(o => o.CustomerId != null)
                .GroupBy(o => o.CustomerId!.Value)
                .Select(g => new { Id = g.Key, Orders = g.Count(), Net = g.Sum(o => o.GrossTotal) });

            var customers = await perCustomer.CountAsync();
            var repeat = await perCustomer.Where(c => c.Orders > 1).CountAsync();

            var created = await _db.Orders
                .Where(o => o.CustomerId != null && o.Status != OrderStatus.Cancelled)
                .GroupBy(o => o.CustomerId!.Value)
                .Where(g => g.Min(o => o.OrderDate) >= from && g.Min(o => o.OrderDate) < to)
                .CountAsync();

            var guests = await SalesQuery.Sales(_db, range)
                .Where(o => o.CustomerId == null)
                .GroupBy(o => 1)
                .Select(g => new { Orders = g.Count(), Net = g.Sum(o => o.GrossTotal) })
                .FirstOrDefaultAsync();

            var ranked = perCustomer.OrderByDescending(c => c.Net).ThenBy(c => c.Id);
            var top = limit is int take ? await ranked.Take(take).ToListAsync() : await ranked.ToListAsync();

            var ids = top.Select(t => t.Id).ToList();
            var people = await _db.Customers.Where(c => ids.Contains(c.id)).ToDictionaryAsync(c => c.id, c => new { c.Name, c.Email });

            return new ReportCustomersDto
            {
                Customers = customers,
                New = created,
                Returning = customers - created,
                Repeat = repeat,
                RepeatRate = ReportMath.Percent(repeat, customers),
                GuestOrders = guests?.Orders ?? 0,
                GuestNetSales = ReportMath.Round(guests?.Net ?? 0m),
                Top = top.Select(t => new TopCustomerDto
                {
                    CustomerId = t.Id,
                    Name = people.TryGetValue(t.Id, out var p) ? p.Name : "Deleted customer",
                    Email = people.TryGetValue(t.Id, out var q) ? q.Email : null,
                    Orders = t.Orders,
                    NetSales = ReportMath.Round(t.Net)
                }).ToList()
            };
        }

        public async Task<List<ReportDiscountRowDto>> DiscountsAsync(ReportRange range)
        {
            var manual = await SalesQuery.Sales(_db, range)
                .Where(o => o.DiscountAmount > 0)
                .GroupBy(o => 1)
                .Select(g => new { Uses = g.Count(), Given = g.Sum(o => o.DiscountAmount), Net = g.Sum(o => o.GrossTotal) })
                .FirstOrDefaultAsync();

            var rows = new List<ReportDiscountRowDto>();

            if (manual != null)
                rows.Add(new ReportDiscountRowDto { Name = "Order discount", Type = "Manual orders", Uses = manual.Uses, Given = ReportMath.Round(manual.Given), NetSales = ReportMath.Round(manual.Net) });

            return rows;
        }

        private sealed class CodRow
        {
            public PaymentStatus Status { get; set; }
            public bool IsCod { get; set; }
            public bool Shipped { get; set; }
            public int Count { get; set; }
            public decimal Amount { get; set; }
        }

        private static List<ReportGroupRowDto> Group(IEnumerable<(string Name, int Orders, decimal Net)> rows)
        {
            var list = rows.ToList();
            var total = list.Sum(r => r.Net);

            return list
                .Select(r => new ReportGroupRowDto
                {
                    Name = r.Name,
                    Orders = r.Orders,
                    NetSales = ReportMath.Round(r.Net),
                    AverageOrderValue = r.Orders > 0 ? ReportMath.Round(r.Net / r.Orders) : 0m,
                    Share = ReportMath.Percent(r.Net, total)
                })
                .OrderByDescending(r => r.NetSales)
                .ThenBy(r => r.Name)
                .ToList();
        }
    }
}
