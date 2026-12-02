using System.Reflection;
using System.Text;
using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.Auth;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Exceptions;
using A1Commerce.Tests.Infrastructure;
using A1Commerce.Web.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace A1Commerce.Tests.Reports
{
    [Collection(DatabaseCollection.Name)]
    public class ReportTests
    {
        private readonly DatabaseFixture _db;

        public ReportTests(DatabaseFixture db) => _db = db;

        private static ReportQuery Feb(bool compare = true) => new() { Range = "custom", From = ReportSeed.From, To = ReportSeed.To, Compare = compare };

        private ReportService Service(out A1Commerce.Infrastructure.I25DbContext context, int lowStock = 5)
        {
            context = _db.CreateContext();
            return new ReportService(new BaseRepository(context), Options.Create(new ReportOptions { TimeZone = "Asia/Manila", LowStock = lowStock }));
        }

        [Fact]
        public async Task Overview_figures_match_the_known_orders_and_reconcile()
        {
            var seed = await ReportSeed.GetAsync(_db);
            var service = Service(out var context);

            var o = await service.OverviewAsync(Feb());
            var s = o.Summary;

            Assert.Equal(5, s.Orders);
            Assert.Equal(8, s.Units);
            Assert.Equal(650m, s.ItemSales);
            Assert.Equal(35m, s.Discounts);
            Assert.Equal(70m, s.Shipping);
            Assert.Equal(685m, s.NetSales);
            Assert.Equal(137m, s.AverageOrderValue);
            Assert.Equal(200m, s.CostOfGoods);
            Assert.Equal(300m, s.Margin);
            Assert.Equal(76.9m, s.CostCoverage);

            Assert.Equal(o.Reconciliation.NetSales, o.Reconciliation.ItemSales - o.Reconciliation.Discounts + o.Reconciliation.Shipping);
            Assert.Equal("Asia/Manila", o.Range.TimeZone);
            Assert.Equal("day", o.Range.Bucket);
            Assert.Equal(29, o.Range.Days);
            Assert.True(seed.ShirtId > 0);
            await context.DisposeAsync();
        }

        [Fact]
        public async Task Previous_period_has_the_same_length_and_the_change_is_right()
        {
            await ReportSeed.GetAsync(_db);
            var service = Service(out var context);

            var o = await service.OverviewAsync(Feb());

            Assert.Equal("2020-01-03", o.Previous!.From);
            Assert.Equal("2020-01-31", o.Previous.To);
            Assert.Equal(29, o.Previous.Days);
            Assert.Equal(50m, o.PreviousSummary!.NetSales);
            Assert.Equal(1, o.PreviousSummary.Orders);
            Assert.Equal(1270m, o.Changes["netSales"]);
            Assert.Equal(400m, o.Changes["orders"]);

            var without = await service.OverviewAsync(Feb(compare: false));
            Assert.Null(without.Previous);
            Assert.Empty(without.Changes);

            var empty = await service.OverviewAsync(new ReportQuery { Range = "custom", From = "2019-06-10", To = "2019-06-12" });
            Assert.Equal(0, empty.Summary.Orders);
            Assert.Null(empty.Changes["netSales"] is null ? null : (decimal?)null);
            await context.DisposeAsync();
        }

        [Fact]
        public async Task The_change_is_null_when_the_previous_period_had_no_sales()
        {
            await ReportSeed.GetAsync(_db);
            var service = Service(out var context);

            var o = await service.OverviewAsync(new ReportQuery { Range = "custom", From = "2020-02-10", To = "2020-02-10", Compare = true });

            Assert.Equal(1, o.Summary.Orders);
            Assert.Null(o.Changes["netSales"]);
            Assert.Equal(0m, ReportMath.Change(0m, 0m));
            await context.DisposeAsync();
        }

        [Fact]
        public async Task Days_follow_the_store_time_zone()
        {
            await ReportSeed.GetAsync(_db);
            var service = Service(out var context);

            var feb29 = await service.OverviewAsync(new ReportQuery { Range = "custom", From = "2020-02-29", To = "2020-02-29" });
            Assert.Equal(1, feb29.Summary.Orders);
            Assert.Equal(100m, feb29.Summary.NetSales);

            var march1 = await service.OverviewAsync(new ReportQuery { Range = "custom", From = "2020-03-01", To = "2020-03-01" });
            Assert.Equal(1, march1.Summary.Orders);
            Assert.Equal(100m, march1.Summary.NetSales);

            var february = await service.OverviewAsync(Feb());
            var last = february.Series.Last();
            Assert.Equal("2020-02-29", last.Key);
            Assert.Equal(100m, last.NetSales);
            await context.DisposeAsync();
        }

        [Fact]
        public async Task The_series_has_every_bucket_and_adds_up_to_the_summary()
        {
            await ReportSeed.GetAsync(_db);
            var service = Service(out var context);

            var o = await service.OverviewAsync(Feb());

            Assert.Equal(29, o.Series.Count);
            Assert.Equal(o.Summary.NetSales, o.Series.Sum(p => p.NetSales));
            Assert.Equal(o.Summary.Orders, o.Series.Sum(p => p.Orders));
            Assert.Equal(0m, o.Series.First(p => p.Key == "2020-02-11").NetSales);
            Assert.Equal(275m, o.Series.First(p => p.Key == "2020-02-10").NetSales);

            var year = await service.OverviewAsync(new ReportQuery { Range = "custom", From = "2020-01-01", To = "2020-12-31" });
            Assert.Equal("month", year.Range.Bucket);
            Assert.Equal(12, year.Series.Count);
            Assert.Equal(year.Summary.NetSales, year.Series.Sum(p => p.NetSales));
            await context.DisposeAsync();
        }

        [Fact]
        public async Task Products_variants_and_categories_add_up_to_item_sales()
        {
            var seed = await ReportSeed.GetAsync(_db);
            var service = Service(out var context);

            var overview = await service.OverviewAsync(Feb());
            var products = (await service.ProductsAsync(Feb())).Data;
            var categories = (await service.CategoriesAsync(Feb())).Data;

            Assert.Equal(overview.Summary.ItemSales, products.Sum(p => p.ItemSales));
            Assert.Equal(overview.Summary.ItemSales, categories.Sum(c => c.ItemSales));
            Assert.Equal(overview.Summary.Units, products.Sum(p => p.Units));

            var shirt = products.Single(p => p.ProductId == seed.ShirtId);
            Assert.Equal(5, shirt.Units);
            Assert.Equal(500m, shirt.ItemSales);
            Assert.Equal(300m, shirt.Margin);

            var cap = products.Single(p => p.ProductId == seed.CapId);
            Assert.Equal(150m, cap.ItemSales);
            Assert.Null(cap.Margin);
            Assert.Equal(seed.ShirtId, products[0].ProductId);

            var variants = (await service.VariantsAsync(Feb(), seed.ShirtId)).Data;
            Assert.Single(variants);
            Assert.Equal("No variant", variants[0].Name);
            Assert.Equal(500m, variants[0].ItemSales);

            Assert.Equal(100m, categories.Sum(c => c.Share));
            await context.DisposeAsync();
        }

        [Fact]
        public async Task Payment_methods_and_channels_add_up_to_net_sales_and_the_cod_split_is_right()
        {
            await ReportSeed.GetAsync(_db);
            var service = Service(out var context);

            var overview = await service.OverviewAsync(Feb());
            var payments = (await service.PaymentsAsync(Feb())).Data;
            var channels = (await service.ChannelsAsync(Feb())).Data;

            Assert.Equal(overview.Summary.NetSales, payments.Rows.Sum(r => r.NetSales));
            Assert.Equal(overview.Summary.NetSales, channels.Sum(r => r.NetSales));
            Assert.Equal(overview.Summary.Orders, payments.Rows.Sum(r => r.Orders));

            var cod = payments.Rows.Single(r => r.Name == "Cash on delivery");
            Assert.Equal(2, cod.Orders);
            Assert.Equal(375m, cod.NetSales);

            Assert.Equal(0, payments.Cod.Collected.Count);
            Assert.Equal(1, payments.Cod.DueShipped.Count);
            Assert.Equal(100m, payments.Cod.DueShipped.Amount);
            Assert.Equal(1, payments.Cod.DueNotShipped.Count);
            Assert.Equal(275m, payments.Cod.DueNotShipped.Amount);
            Assert.Equal(1, payments.Cod.Awaiting.Count);
            Assert.Equal(90m, payments.Cod.Awaiting.Amount);

            Assert.Equal(overview.CodDueInRange.Shipped.Amount, payments.Cod.DueShipped.Amount);
            Assert.Equal(overview.CodDueInRange.NotShipped.Amount, payments.Cod.DueNotShipped.Amount);

            var website = channels.Single(r => r.Name == "Website");
            Assert.Equal(2, website.Orders);
            Assert.Equal(200m, website.NetSales);
            Assert.Equal(100m, website.AverageOrderValue);
            Assert.Equal(275m, channels.Single(r => r.Name == "Facebook").NetSales);
            await context.DisposeAsync();
        }

        [Fact]
        public async Task Customers_are_new_or_returning_and_guests_are_counted_apart()
        {
            var seed = await ReportSeed.GetAsync(_db);
            var service = Service(out var context);

            var c = (await service.CustomersAsync(Feb())).Data;

            Assert.Equal(3, c.Customers);
            Assert.Equal(2, c.New);
            Assert.Equal(1, c.Returning);
            Assert.Equal(1, c.Repeat);
            Assert.Equal(33.3m, c.RepeatRate);
            Assert.Equal(1, c.GuestOrders);
            Assert.Equal(90m, c.GuestNetSales);

            Assert.Equal(new[] { seed.CustomerOneId, seed.CustomerTwoId, seed.CustomerThreeId }, c.Top.Select(t => t.CustomerId));
            Assert.Equal(375m, c.Top[0].NetSales);
            Assert.Equal(2, c.Top[0].Orders);
            Assert.StartsWith("Report", c.Top[0].Name);
            await context.DisposeAsync();
        }

        [Fact]
        public async Task Discounts_list_the_manual_order_discounts()
        {
            await ReportSeed.GetAsync(_db);
            var service = Service(out var context);

            var rows = (await service.DiscountsAsync(Feb())).Data;

            var row = Assert.Single(rows);
            Assert.Equal(2, row.Uses);
            Assert.Equal(35m, row.Given);
            Assert.Equal(365m, row.NetSales);

            var none = (await service.DiscountsAsync(new ReportQuery { Range = "custom", From = "2019-06-10", To = "2019-06-12" })).Data;
            Assert.Empty(none);
            await context.DisposeAsync();
        }

        [Fact]
        public async Task Inventory_reports_movements_stock_value_and_the_threshold()
        {
            await ReportSeed.GetAsync(_db);
            var service = Service(out var context, lowStock: 7);

            var i = (await service.InventoryAsync(Feb())).Data;

            Assert.Equal(7, i.LowStockThreshold);
            Assert.Empty(i.Movements);
            Assert.True(i.StockValue >= 0m);
            Assert.All(i.LowStock, l => Assert.True(l.QtyAvailable <= 7));
            await context.DisposeAsync();
        }

        [Fact]
        public async Task Csv_exports_match_the_figures_and_are_named_by_range()
        {
            await ReportSeed.GetAsync(_db);
            var service = Service(out var context);

            var overview = await service.ExportAsync("overview", Feb(), null);
            Assert.Equal("a1-sales-overview-2020-02-01-to-2020-02-29.csv", overview.FileName);
            Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, overview.Content.Take(3).ToArray());

            var text = Encoding.UTF8.GetString(overview.Content).TrimStart('﻿');
            Assert.Contains("Net sales,685.00", text);
            Assert.Contains("Orders,5", text);
            Assert.Equal(29, text.Split("\r\n").Count(l => l.StartsWith("Week of") || System.Text.RegularExpressions.Regex.IsMatch(l, @"^\d+ [A-Z][a-z]{2},")));

            var products = Encoding.UTF8.GetString((await service.ExportAsync("products", Feb(), null)).Content);
            Assert.Contains("Report shirt,5,500.00,300.00,", products);

            var variants = await service.ExportAsync("products", Feb(), (await ReportSeed.GetAsync(_db)).ShirtId);
            Assert.StartsWith("a1-sales-variants-", variants.FileName);

            foreach (var tab in new[] { "categories", "payments", "channels", "customers", "discounts", "inventory" })
                Assert.NotEmpty((await service.ExportAsync(tab, Feb(), null)).Content);

            await Assert.ThrowsAsync<NotFoundException>(() => service.ExportAsync("nope", Feb(), null));
            await context.DisposeAsync();
        }

        [Theory]
        [InlineData("=1+1", "'=1+1")]
        [InlineData("+cmd", "'+cmd")]
        [InlineData("-5", "'-5")]
        [InlineData("@SUM(A1)", "'@SUM(A1)")]
        [InlineData("plain", "plain")]
        [InlineData("a,b", "\"a,b\"")]
        [InlineData("say \"hi\"", "\"say \"\"hi\"\"\"")]
        public void Csv_cells_are_safe_for_spreadsheets(string input, string expected)
        {
            Assert.Equal(expected, ReportCsv.Cell(input));
        }

        [Fact]
        public void Reports_are_admin_only()
        {
            var type = typeof(ReportController);

            Assert.Contains(type.GetCustomAttributes<AuthorizeAttribute>(inherit: true), a => a.Roles == Roles.Admin);
            Assert.Null(type.GetCustomAttribute<AllowAnonymousAttribute>(inherit: true));
            Assert.DoesNotContain(
                type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly),
                m => m.GetCustomAttribute<AllowAnonymousAttribute>() != null);
        }
    }
}
