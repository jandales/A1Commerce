using A1Commerce.Core.DTO;
using A1Commerce.Core.Exceptions;

namespace A1Commerce.BusinessLayer.Implementation
{
    internal sealed class ReportExport
    {
        public static readonly string[] Tabs = { "overview", "products", "categories", "payments", "channels", "customers", "discounts", "inventory" };

        private readonly ReportService _service;
        private readonly ReportRange _range;

        public ReportExport(ReportService service, ReportRange range)
        {
            _service = service;
            _range = range;
        }

        public async Task<ReportFile> BuildAsync(string tab, ReportQuery query, int? productId)
        {
            var name = (tab ?? string.Empty).ToLowerInvariant();

            if (!Tabs.Contains(name))
                throw NotFoundException.ForEntity("Report");

            var rows = new List<IEnumerable<string?>>();
            var fileTab = name;

            switch (name)
            {
                case "overview":
                    await Overview(rows, query);
                    break;
                case "products" when productId.HasValue:
                    Variants(rows, await _service.VariantsAsync(query, productId.Value));
                    fileTab = "variants-" + productId.Value;
                    break;
                case "products":
                    Products(rows, await _service.ProductsAsync(query));
                    break;
                case "categories":
                    Categories(rows, await _service.CategoriesAsync(query));
                    break;
                case "payments":
                    Payments(rows, await _service.PaymentsAsync(query));
                    break;
                case "channels":
                    Groups(rows, "Channel", await _service.ChannelsAsync(query));
                    break;
                case "customers":
                    Customers(rows, await _service.CustomersAsync(query, null));
                    break;
                case "discounts":
                    Discounts(rows, await _service.DiscountsAsync(query));
                    break;
                default:
                    Inventory(rows, await _service.InventoryAsync(query));
                    break;
            }

            return new ReportFile { FileName = $"a1-sales-{fileTab}-{_range.Slug}.csv", Content = ReportCsv.Build(rows) };
        }

        private async Task Overview(List<IEnumerable<string?>> rows, ReportQuery query)
        {
            var o = await _service.OverviewAsync(query);
            var s = o.Summary;
            var p = o.PreviousSummary;

            string Change(string key) => o.Changes.TryGetValue(key, out var v) && v.HasValue ? ReportCsv.Percent(v.Value) : string.Empty;
            string Before(decimal? value) => p == null ? string.Empty : ReportCsv.Money(value);

            rows.Add(new[] { "Figure", o.Range.Label, o.Previous == null ? string.Empty : "Previous (" + o.Previous.Label + ")", "Change %" });
            rows.Add(new[] { "Net sales", ReportCsv.Money(s.NetSales), Before(p?.NetSales), Change("netSales") });
            rows.Add(new[] { "Orders", ReportCsv.Number(s.Orders), p == null ? string.Empty : ReportCsv.Number(p.Orders), Change("orders") });
            rows.Add(new[] { "Average order value", ReportCsv.Money(s.AverageOrderValue), Before(p?.AverageOrderValue), Change("averageOrderValue") });
            rows.Add(new[] { "Items sold", ReportCsv.Number(s.Units), p == null ? string.Empty : ReportCsv.Number(p.Units), Change("units") });
            rows.Add(new[] { "Item sales", ReportCsv.Money(s.ItemSales), Before(p?.ItemSales), Change("itemSales") });
            rows.Add(new[] { "Discounts", ReportCsv.Money(s.Discounts), Before(p?.Discounts), string.Empty });
            rows.Add(new[] { "Shipping", ReportCsv.Money(s.Shipping), Before(p?.Shipping), string.Empty });
            rows.Add(new[] { "Margin", ReportCsv.Money(s.Margin), Before(p?.Margin), Change("margin") });
            rows.Add(new[] { "Cost coverage %", ReportCsv.Percent(s.CostCoverage), p == null ? string.Empty : ReportCsv.Percent(p.CostCoverage), string.Empty });
            rows.Add(new[] { "COD cash due, shipped", ReportCsv.Money(o.CodDueNow.Shipped.Amount), string.Empty, string.Empty });
            rows.Add(new[] { "COD cash due, not shipped", ReportCsv.Money(o.CodDueNow.NotShipped.Amount), string.Empty, string.Empty });
            rows.Add(Array.Empty<string>());
            rows.Add(new[] { "Period", "Net sales", "Orders" });

            foreach (var point in o.Series)
                rows.Add(new[] { point.Label, ReportCsv.Money(point.NetSales), ReportCsv.Number(point.Orders) });
        }

        private static void Products(List<IEnumerable<string?>> rows, ReportResult<List<ReportProductRowDto>> result)
        {
            rows.Add(new[] { "Product", "Units sold", "Item sales", "Margin", "Stock now" });

            foreach (var r in result.Data)
                rows.Add(new[] { r.Name, ReportCsv.Number(r.Units), ReportCsv.Money(r.ItemSales), ReportCsv.Money(r.Margin), ReportCsv.Number(r.Stock) });
        }

        private static void Variants(List<IEnumerable<string?>> rows, ReportResult<List<ReportVariantRowDto>> result)
        {
            rows.Add(new[] { "Variant", "Units sold", "Item sales", "Stock now" });

            foreach (var r in result.Data)
                rows.Add(new[] { r.Name, ReportCsv.Number(r.Units), ReportCsv.Money(r.ItemSales), ReportCsv.Number(r.Stock) });
        }

        private static void Categories(List<IEnumerable<string?>> rows, ReportResult<List<ReportCategoryRowDto>> result)
        {
            rows.Add(new[] { "Category", "Products sold", "Units sold", "Item sales", "Margin", "Share %" });

            foreach (var r in result.Data)
                rows.Add(new[] { r.Name, ReportCsv.Number(r.Products), ReportCsv.Number(r.Units), ReportCsv.Money(r.ItemSales), ReportCsv.Money(r.Margin), ReportCsv.Percent(r.Share) });
        }

        private static void Groups(List<IEnumerable<string?>> rows, string label, ReportResult<List<ReportGroupRowDto>> result) => Groups(rows, label, result.Data);

        private static void Groups(List<IEnumerable<string?>> rows, string label, List<ReportGroupRowDto> data)
        {
            rows.Add(new[] { label, "Orders", "Net sales", "Average order value", "Share %" });

            foreach (var r in data)
                rows.Add(new[] { r.Name, ReportCsv.Number(r.Orders), ReportCsv.Money(r.NetSales), ReportCsv.Money(r.AverageOrderValue), ReportCsv.Percent(r.Share) });
        }

        private static void Payments(List<IEnumerable<string?>> rows, ReportResult<ReportPaymentsDto> result)
        {
            Groups(rows, "Payment method", result.Data.Rows);
            rows.Add(Array.Empty<string>());
            rows.Add(new[] { "Payment status", "Orders", "Amount" });

            foreach (var (label, value) in new[]
            {
                ("COD collected", result.Data.Cod.Collected),
                ("COD due, shipped", result.Data.Cod.DueShipped),
                ("COD due, not shipped", result.Data.Cod.DueNotShipped),
                ("Awaiting payment", result.Data.Cod.Awaiting)
            })
                rows.Add(new[] { label, ReportCsv.Number(value.Count), ReportCsv.Money(value.Amount) });
        }

        private static void Customers(List<IEnumerable<string?>> rows, ReportResult<ReportCustomersDto> result)
        {
            var c = result.Data;
            rows.Add(new[] { "Customers", "New", "Returning", "Bought more than once", "Repeat purchase rate %", "Guest orders", "Guest net sales" });
            rows.Add(new[] { ReportCsv.Number(c.Customers), ReportCsv.Number(c.New), ReportCsv.Number(c.Returning), ReportCsv.Number(c.Repeat), ReportCsv.Percent(c.RepeatRate), ReportCsv.Number(c.GuestOrders), ReportCsv.Money(c.GuestNetSales) });
            rows.Add(Array.Empty<string>());
            rows.Add(new[] { "Customer", "Email", "Orders", "Net sales" });

            foreach (var t in c.Top)
                rows.Add(new[] { t.Name, t.Email, ReportCsv.Number(t.Orders), ReportCsv.Money(t.NetSales) });
        }

        private static void Discounts(List<IEnumerable<string?>> rows, ReportResult<List<ReportDiscountRowDto>> result)
        {
            rows.Add(new[] { "Discount", "Type", "Uses", "Discount given", "Net sales on those orders" });

            foreach (var d in result.Data)
                rows.Add(new[] { d.Name, d.Type, ReportCsv.Number(d.Uses), ReportCsv.Money(d.Given), ReportCsv.Money(d.NetSales) });
        }

        private static void Inventory(List<IEnumerable<string?>> rows, ReportResult<ReportInventoryDto> result)
        {
            var i = result.Data;
            rows.Add(new[] { "Movement", "Movements", "Units" });

            foreach (var m in i.Movements)
                rows.Add(new[] { m.Reason, ReportCsv.Number(m.Movements), ReportCsv.Number(m.Units) });

            rows.Add(Array.Empty<string>());
            rows.Add(new[] { "Stock value now", ReportCsv.Money(i.StockValue) });
            rows.Add(new[] { "Variants with units and no cost", ReportCsv.Number(i.VariantsWithoutCost) });
            rows.Add(Array.Empty<string>());
            rows.Add(new[] { "Low or out of stock (at most " + i.LowStockThreshold + ")", "Variant", "Units available", "Sold in range" });

            foreach (var l in i.LowStock)
                rows.Add(new[] { l.Name, l.VariantName, ReportCsv.Number(l.QtyAvailable), ReportCsv.Number(l.SoldInRange) });
        }
    }
}
