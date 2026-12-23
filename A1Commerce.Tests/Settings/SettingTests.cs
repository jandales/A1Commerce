using System.Reflection;
using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.Auth;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Core.Exceptions;
using A1Commerce.Tests.Infrastructure;
using A1Commerce.Tests.Reports;
using A1Commerce.Web.Controllers;
using A1Commerce.Web.Validator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace A1Commerce.Tests.Settings
{
    [Collection(DatabaseCollection.Name)]
    public class SettingTests
    {
        private readonly DatabaseFixture _db;

        public SettingTests(DatabaseFixture db) => _db = db;

        private sealed class Services
        {
            public Services(BaseRepository repository, IMemoryCache cache)
            {
                Read = new StoreSettingService(repository);
                General = new GeneralSettingService(repository, cache);
                Company = new CompanySettingService(repository, cache);
                Inventory = new InventorySettingService(repository, cache);
                Payments = new PaymentSettingService(repository, cache);
            }

            public StoreSettingService Read { get; }
            public GeneralSettingService General { get; }
            public CompanySettingService Company { get; }
            public InventorySettingService Inventory { get; }
            public PaymentSettingService Payments { get; }

            public Task<StoreSettingsDto> GetAsync() => Read.GetAsync();
            public Task<SettingOptionsDto> OptionsAsync() => Read.OptionsAsync();
            public Task<PublicSettingsDto> PublicAsync() => Read.PublicAsync();
            public Task<GeneralSettingsDto> SaveGeneralAsync(GeneralSettingsDto r) => General.SaveAsync(r);
            public Task<CompanySettingsDto> SaveCompanyAsync(CompanySettingsDto r) => Company.SaveAsync(r);
            public Task<InventorySettingsDto> SaveInventoryAsync(InventorySettingsDto r) => Inventory.SaveAsync(r);
            public Task<PaymentSettingsDto> SavePaymentsAsync(PaymentSettingsDto r) => Payments.SaveAsync(r);
        }

        private (Services Service, StoreSettingsReader Reader, A1Commerce.Infrastructure.I25DbContext Context) Create()
        {
            var context = _db.CreateContext();
            var repository = new BaseRepository(context);
            var cache = new MemoryCache(new MemoryCacheOptions());

            return (new Services(repository, cache), new StoreSettingsReader(repository, cache, Microsoft.Extensions.Options.Options.Create(new ReportOptions())), context);
        }

        private static GeneralSettingsDto GeneralFrom(GeneralSettingsDto o) => new()
        {
            StoreName = o.StoreName, Tagline = o.Tagline, StoreUrl = o.StoreUrl, StoreEmail = o.StoreEmail, TimeZone = o.TimeZone,
            DateFormat = o.DateFormat, TimeFormat = o.TimeFormat, CurrencyCode = o.CurrencyCode, IntConcurrencyId = o.IntConcurrencyId
        };

        [Fact]
        public async Task The_migration_seeds_one_row_with_the_defaults()
        {
            var (service, _, context) = Create();

            var s = await service.GetAsync();

            Assert.Equal("Asia/Manila", s.General.TimeZone);
            Assert.Equal(5, s.Inventory.LowStockThreshold);
            Assert.True(s.Payments.CashOnDeliveryEnabled && s.Payments.OtherEnabled);
            Assert.Equal(1, await context.StoreSettings.CountAsync());

            context.StoreSettings.Add(new StoreSetting { id = 2 });
            await Assert.ThrowsAnyAsync<Exception>(() => context.SaveChangesAsync());
            await context.DisposeAsync();
        }

        [Fact]
        public async Task A_save_changes_only_its_own_section()
        {
            var (service, _, context) = Create();
            var before = await service.GetAsync();

            try
            {
                var general = GeneralFrom(before.General);
                general.StoreName = "  Renamed shop  ";
                general.Tagline = "   ";
                general.StoreEmail = " shop@example.com ";
                general.CurrencyCode = "php";
                var saved = await service.SaveGeneralAsync(general);

                Assert.Equal("Renamed shop", saved.StoreName);
                Assert.Null(saved.Tagline);
                Assert.Equal("shop@example.com", saved.StoreEmail);
                Assert.Equal("PHP", saved.CurrencyCode);
                Assert.NotEqual(before.General.IntConcurrencyId, saved.IntConcurrencyId);

                var after = await service.GetAsync();
                Assert.Equal(before.Inventory.LowStockThreshold, after.Inventory.LowStockThreshold);
                Assert.Equal(before.Company.CompanyName, after.Company.CompanyName);
                Assert.Equal(before.Payments.GCashEnabled, after.Payments.GCashEnabled);
            }
            finally
            {
                var current = await service.GetAsync();
                var restore = GeneralFrom(before.General);
                restore.IntConcurrencyId = current.General.IntConcurrencyId;
                await service.SaveGeneralAsync(restore);
                await context.DisposeAsync();
            }
        }

        [Fact]
        public async Task A_stale_save_is_refused_and_changes_nothing()
        {
            var (service, _, context) = Create();
            var start = await service.GetAsync();

            try
            {
                var first = await service.SaveInventoryAsync(new InventorySettingsDto { LowStockThreshold = 9, IntConcurrencyId = start.Inventory.IntConcurrencyId });

                await Assert.ThrowsAsync<ConflictException>(() => service.SaveInventoryAsync(new InventorySettingsDto { LowStockThreshold = 1, IntConcurrencyId = start.Inventory.IntConcurrencyId }));

                Assert.Equal(9, (await service.GetAsync()).Inventory.LowStockThreshold);
                Assert.NotEqual(start.Inventory.IntConcurrencyId, first.IntConcurrencyId);
            }
            finally
            {
                var current = await service.GetAsync();
                await service.SaveInventoryAsync(new InventorySettingsDto { LowStockThreshold = start.Inventory.LowStockThreshold, IntConcurrencyId = current.Inventory.IntConcurrencyId });
                await context.DisposeAsync();
            }
        }

        [Fact]
        public async Task A_save_updates_the_cached_snapshot_the_rest_of_the_app_reads()
        {
            var (service, reader, context) = Create();
            var start = await service.GetAsync();

            try
            {
                Assert.Equal(start.Inventory.LowStockThreshold, (await reader.GetAsync()).LowStockThreshold);

                await service.SaveInventoryAsync(new InventorySettingsDto { LowStockThreshold = 12, IntConcurrencyId = start.Inventory.IntConcurrencyId });

                Assert.Equal(12, (await reader.GetAsync()).LowStockThreshold);
            }
            finally
            {
                var current = await service.GetAsync();
                await service.SaveInventoryAsync(new InventorySettingsDto { LowStockThreshold = start.Inventory.LowStockThreshold, IntConcurrencyId = current.Inventory.IntConcurrencyId });
                await context.DisposeAsync();
            }
        }

        [Fact]
        public async Task A_turned_off_payment_method_is_refused_on_new_orders_and_mark_as_paid()
        {
            var (service, reader, context) = Create();
            var start = await service.GetAsync();
            var product = await _db.CreateProductAsync();
            await using (var stock = _db.CreateContext())
            {
                stock.ProductStocks.Add(new ProductStock { ProductId = product.id, QtyAvailable = 5 });
                await stock.SaveChangesAsync();
            }

            await using var shipContext = _db.CreateContext();
            var method = new ShippingMethod { Name = $"Settings ship {Guid.NewGuid():N}", Fee = 0m };
            shipContext.ShippingMethods.Add(method);
            await shipContext.SaveChangesAsync();

            var repository = new BaseRepository(context);
            var orders = new OrderBusinessLayer(repository, new TestCurrentUser(_db.UserId), new OrderStockService(repository), reader, new OrderServices(repository, new TestCurrentUser(_db.UserId), new OrderStockService(repository), reader));

            OrderRequest Request(PaymentMethod payment, PaymentStatus status) => new()
            {
                Address = new OrderAddressDto { FirstName = "A", LastName = "B", Phone = "1", Line1 = "x", City = "y", Country = "z" },
                ShippingMethodId = method.id,
                Channel = OrderChannel.Phone,
                PaymentMethod = payment,
                PaymentStatus = status,
                Lines = { new OrderLineDto { ProductId = product.id, Quantity = 1 } }
            };

            try
            {
                var allowed = await orders.CreateManualAsync(Request(PaymentMethod.GCash, PaymentStatus.Awaiting));

                await service.SavePaymentsAsync(new PaymentSettingsDto
                {
                    CashOnDeliveryEnabled = true, CashEnabled = true, BankTransferEnabled = true, GCashEnabled = false, MayaEnabled = true, OtherEnabled = true,
                    IntConcurrencyId = start.Payments.IntConcurrencyId
                });

                var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => orders.CreateManualAsync(Request(PaymentMethod.GCash, PaymentStatus.Paid)));
                Assert.Contains("PaymentMethod", ex.Errors!.Keys);
                await Assert.ThrowsAsync<BusinessRuleException>(() => orders.MarkPaidAsync(allowed.id, new MarkOrderPaidRequest { Method = PaymentMethod.GCash }));

                var maya = await orders.CreateManualAsync(Request(PaymentMethod.Maya, PaymentStatus.Paid));
                Assert.Equal(PaymentStatus.Paid, maya.Payment!.Status);

                var existing = await orders.GetByIdAsync(allowed.id);
                Assert.Equal(PaymentMethod.GCash, existing!.Payment!.Method);
            }
            finally
            {
                var current = await service.GetAsync();
                await service.SavePaymentsAsync(new PaymentSettingsDto
                {
                    CashOnDeliveryEnabled = start.Payments.CashOnDeliveryEnabled, CashEnabled = start.Payments.CashEnabled, BankTransferEnabled = start.Payments.BankTransferEnabled,
                    GCashEnabled = start.Payments.GCashEnabled, MayaEnabled = start.Payments.MayaEnabled, OtherEnabled = start.Payments.OtherEnabled,
                    IntConcurrencyId = current.Payments.IntConcurrencyId
                });
                await context.DisposeAsync();
            }
        }

        [Fact]
        public async Task Reports_follow_the_saved_time_zone()
        {
            await ReportSeed.GetAsync(_db);
            await using var context = _db.CreateContext();
            var repository = new BaseRepository(context);
            var query = new ReportQuery { Range = "custom", From = "2020-02-29", To = "2020-02-29" };

            var manila = await new ReportService(repository, new TestSettings(timeZone: "Asia/Manila")).OverviewAsync(query);
            var utc = await new ReportService(repository, new TestSettings(timeZone: "UTC")).OverviewAsync(query);

            Assert.Equal(1, manila.Summary.Orders);
            Assert.Equal(2, utc.Summary.Orders);
            Assert.Equal("UTC", utc.Range.TimeZone);
        }

        [Fact]
        public async Task Options_list_the_allowed_values()
        {
            var (service, _, context) = Create();

            var o = await service.OptionsAsync();

            Assert.Contains(o.TimeZones, z => z.Id == "Asia/Manila");
            Assert.All(o.TimeZones, z => Assert.StartsWith("UTC", z.Offset));
            Assert.Equal(SettingValues.DateFormats, o.DateFormats.Select(f => f.Value));
            Assert.Equal("2 Nov 2026", o.DateFormats[0].Label);
            Assert.Equal(new[] { "12h", "24h" }, o.TimeFormats.Select(f => f.Value));
            Assert.Contains(o.Currencies, c => c.Code == "USD" && c.Symbol == "$");
            Assert.Contains(o.Currencies, c => c.Code == "PHP");
            await context.DisposeAsync();
        }

        [Fact]
        public async Task The_public_view_has_no_email_and_lists_the_enabled_methods()
        {
            var (service, _, context) = Create();

            var view = await service.PublicAsync();

            Assert.DoesNotContain(typeof(PublicSettingsDto).GetProperties(), p => p.Name.Contains("Email", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(typeof(PublicCompanyDto).GetProperties(), p => p.Name.Contains("Email", StringComparison.OrdinalIgnoreCase));
            Assert.Equal(6, view.PaymentMethods.Count);
            Assert.False(string.IsNullOrEmpty(view.StoreName));
            await context.DisposeAsync();
        }

        [Fact]
        public void Validators_refuse_bad_values()
        {
            var general = new GeneralSettingsValidatorHarness();

            Assert.True(general.Check(g => { }).IsValid);
            Assert.False(general.Check(g => g.StoreName = "").IsValid);
            Assert.False(general.Check(g => g.StoreName = new string('x', 101)).IsValid);
            Assert.False(general.Check(g => g.TimeZone = "Not/AZone").IsValid);
            Assert.False(general.Check(g => g.DateFormat = "dd-MM").IsValid);
            Assert.False(general.Check(g => g.TimeFormat = "36h").IsValid);
            Assert.False(general.Check(g => g.CurrencyCode = "ZZZ").IsValid);
            Assert.False(general.Check(g => g.StoreEmail = "nope").IsValid);
            Assert.False(general.Check(g => g.StoreUrl = "shop.example.com").IsValid);
            Assert.True(general.Check(g => g.StoreUrl = "https://shop.example.com").IsValid);
            Assert.False(general.Check(g => g.IntConcurrencyId = null).IsValid);

            Assert.False(new InventorySettingsDtoValidator().Validate(new InventorySettingsDto { LowStockThreshold = 1001, IntConcurrencyId = 0 }).IsValid);
            Assert.False(new InventorySettingsDtoValidator().Validate(new InventorySettingsDto { LowStockThreshold = -1, IntConcurrencyId = 0 }).IsValid);
            Assert.True(new InventorySettingsDtoValidator().Validate(new InventorySettingsDto { LowStockThreshold = 1000, IntConcurrencyId = 0 }).IsValid);

            Assert.False(new CompanySettingsDtoValidator().Validate(new CompanySettingsDto { CompanyPostalCode = new string('1', 21), IntConcurrencyId = 0 }).IsValid);
            Assert.True(new CompanySettingsDtoValidator().Validate(new CompanySettingsDto { IntConcurrencyId = 0 }).IsValid);

            var none = new PaymentSettingsDto { IntConcurrencyId = 0 };
            Assert.False(new PaymentSettingsDtoValidator().Validate(none).IsValid);
            none.MayaEnabled = true;
            Assert.True(new PaymentSettingsDtoValidator().Validate(none).IsValid);
        }

        [Theory]
        [InlineData(typeof(SettingController))]
        [InlineData(typeof(GeneralSettingController))]
        [InlineData(typeof(CompanySettingController))]
        [InlineData(typeof(InventorySettingController))]
        [InlineData(typeof(PaymentSettingController))]
        public void Setting_controllers_are_admin_only_and_only_the_public_action_is_open(Type type)
        {
            Assert.Contains(type.GetCustomAttributes<AuthorizeAttribute>(inherit: true), a => a.Roles == Roles.Admin);

            var open = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttribute<AllowAnonymousAttribute>() != null)
                .Select(m => m.Name);

            Assert.Equal(type == typeof(SettingController) ? new[] { "Public" } : Array.Empty<string>(), open);
        }

        private sealed class GeneralSettingsValidatorHarness
        {
            private readonly GeneralSettingsDtoValidator _validator = new();

            public FluentValidation.Results.ValidationResult Check(Action<GeneralSettingsDto> change)
            {
                var dto = new GeneralSettingsDto
                {
                    StoreName = "Shop", TimeZone = "Asia/Manila", DateFormat = "d MMM yyyy", TimeFormat = "12h", CurrencyCode = "USD", IntConcurrencyId = 0
                };
                change(dto);

                return _validator.Validate(dto);
            }
        }
    }
}
