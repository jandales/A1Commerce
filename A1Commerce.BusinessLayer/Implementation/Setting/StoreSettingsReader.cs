using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace A1Commerce.BusinessLayer.Implementation
{
    public class StoreSettingsReader : IStoreSettings
    {
        public const string CacheKey = "store-settings";

        private readonly I25DbContext _db;
        private readonly IMemoryCache _cache;
        private readonly ReportOptions _fallback;

        public StoreSettingsReader(IRepository repository, IMemoryCache cache, IOptions<ReportOptions> fallback)
        {
            _db = repository.Context;
            _cache = cache;
            _fallback = fallback.Value;
        }

        public async Task<StoreSettingsSnapshot> GetAsync()
        {
            if (_cache.TryGetValue(CacheKey, out StoreSettingsSnapshot? cached) && cached != null)
                return cached;

            var row = await _db.StoreSettings.AsNoTracking().FirstOrDefaultAsync(s => s.id == 1);
            var snapshot = row == null ? Defaults() : From(row);

            _cache.Set(CacheKey, snapshot, TimeSpan.FromMinutes(5));

            return snapshot;
        }

        private StoreSettingsSnapshot Defaults() => new()
        {
            TimeZone = string.IsNullOrWhiteSpace(_fallback.TimeZone) ? SettingValues.DefaultTimeZone : _fallback.TimeZone,
            LowStockThreshold = _fallback.LowStock
        };

        private static StoreSettingsSnapshot From(StoreSetting s) => new()
        {
            StoreName = s.StoreName,
            Tagline = s.Tagline,
            StoreUrl = s.StoreUrl,
            StoreEmail = s.StoreEmail,
            TimeZone = s.TimeZone,
            DateFormat = s.DateFormat,
            TimeFormat = s.TimeFormat,
            CurrencyCode = s.CurrencyCode,
            CompanyName = s.CompanyName,
            CompanyAddress = s.CompanyAddress,
            CompanyCity = s.CompanyCity,
            CompanyRegion = s.CompanyRegion,
            CompanyCountry = s.CompanyCountry,
            CompanyPostalCode = s.CompanyPostalCode,
            CompanyPhone = s.CompanyPhone,
            LowStockThreshold = s.LowStockThreshold,
            CashOnDeliveryEnabled = s.CashOnDeliveryEnabled,
            CashEnabled = s.CashEnabled,
            BankTransferEnabled = s.BankTransferEnabled,
            GCashEnabled = s.GCashEnabled,
            MayaEnabled = s.MayaEnabled,
            OtherEnabled = s.OtherEnabled
        };
    }
}
