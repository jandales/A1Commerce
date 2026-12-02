using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.DTO;
using A1Commerce.Infrastructure;

namespace A1Commerce.BusinessLayer.Implementation
{
    public class ReportService : IReportService
    {
        private readonly I25DbContext _db;
        private readonly IStoreSettings _settings;

        public ReportService(IRepository repository, IStoreSettings settings)
        {
            _db = repository.Context;
            _settings = settings;
        }

        public async Task<ReportOverviewDto> OverviewAsync(ReportQuery query)
        {
            var range = await ResolveAsync(query);
            var overview = new OverviewQueries(_db);

            var summary = await overview.SummaryAsync(range);
            var series = await overview.SeriesAsync(range);
            var codNow = await overview.CodDueAsync(null);
            var codRange = await overview.CodDueAsync(range);

            var result = new ReportOverviewDto
            {
                Range = range.ToDto(),
                Summary = summary,
                Series = series,
                Reconciliation = new ReconciliationDto
                {
                    ItemSales = summary.ItemSales,
                    Discounts = summary.Discounts,
                    Shipping = summary.Shipping,
                    NetSales = summary.NetSales
                },
                CodDueNow = codNow,
                CodDueInRange = codRange
            };

            if (query.Compare)
            {
                var previous = range.Previous();
                var before = await overview.SummaryAsync(previous);

                result.Previous = previous.ToDto();
                result.PreviousSummary = before;
                result.Changes = new Dictionary<string, decimal?>
                {
                    ["netSales"] = ReportMath.Change(summary.NetSales, before.NetSales),
                    ["orders"] = ReportMath.Change(summary.Orders, before.Orders),
                    ["averageOrderValue"] = ReportMath.Change(summary.AverageOrderValue, before.AverageOrderValue),
                    ["units"] = ReportMath.Change(summary.Units, before.Units),
                    ["itemSales"] = ReportMath.Change(summary.ItemSales, before.ItemSales),
                    ["margin"] = ReportMath.Change(summary.Margin ?? 0m, before.Margin ?? 0m)
                };
            }

            return result;
        }

        public async Task<ReportResult<List<ReportProductRowDto>>> ProductsAsync(ReportQuery query)
        {
            var range = await ResolveAsync(query);
            return Wrap(range, await new ProductQueries(_db).ProductsAsync(range));
        }

        public async Task<ReportResult<List<ReportVariantRowDto>>> VariantsAsync(ReportQuery query, int productId)
        {
            var range = await ResolveAsync(query);
            return Wrap(range, await new ProductQueries(_db).VariantsAsync(range, productId));
        }

        public async Task<ReportResult<List<ReportCategoryRowDto>>> CategoriesAsync(ReportQuery query)
        {
            var range = await ResolveAsync(query);
            return Wrap(range, await new ProductQueries(_db).CategoriesAsync(range));
        }

        public async Task<ReportResult<ReportPaymentsDto>> PaymentsAsync(ReportQuery query)
        {
            var range = await ResolveAsync(query);
            return Wrap(range, await new SalesBreakdownQueries(_db).PaymentsAsync(range));
        }

        public async Task<ReportResult<List<ReportGroupRowDto>>> ChannelsAsync(ReportQuery query)
        {
            var range = await ResolveAsync(query);
            return Wrap(range, await new SalesBreakdownQueries(_db).ChannelsAsync(range));
        }

        public async Task<ReportResult<ReportCustomersDto>> CustomersAsync(ReportQuery query) => await CustomersAsync(query, 10);

        public async Task<ReportResult<List<ReportDiscountRowDto>>> DiscountsAsync(ReportQuery query)
        {
            var range = await ResolveAsync(query);
            return Wrap(range, await new SalesBreakdownQueries(_db).DiscountsAsync(range));
        }

        public async Task<ReportResult<ReportInventoryDto>> InventoryAsync(ReportQuery query)
        {
            var range = await ResolveAsync(query);
            return Wrap(range, await new InventoryQueries(_db).InventoryAsync(range, (await _settings.GetAsync()).LowStockThreshold));
        }

        public async Task<ReportFile> ExportAsync(string tab, ReportQuery query, int? productId) =>
            await new ReportExport(this, await ResolveAsync(query)).BuildAsync(tab, query, productId);

        internal async Task<ReportResult<ReportCustomersDto>> CustomersAsync(ReportQuery query, int? limit)
        {
            var range = await ResolveAsync(query);
            return Wrap(range, await new SalesBreakdownQueries(_db).CustomersAsync(range, limit));
        }

        private async Task<ReportRange> ResolveAsync(ReportQuery query)
        {
            var settings = await _settings.GetAsync();
            return ReportRange.Resolve(query.Range, query.From, query.To, ReportRange.FindZone(settings.TimeZone), DateTime.UtcNow);
        }

        private static ReportResult<T> Wrap<T>(ReportRange range, T data) => new() { Range = range.ToDto(), Data = data };
    }
}
