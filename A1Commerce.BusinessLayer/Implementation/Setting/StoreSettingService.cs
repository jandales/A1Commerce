using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Core.Exceptions;
using A1Commerce.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation
{
    public class StoreSettingService : IStoreSettingService
    {
        private readonly I25DbContext _db;

        public StoreSettingService(IRepository repository)
        {
            _db = repository.Context;
        }

        public async Task<StoreSettingsDto> GetAsync()
        {
            var row = await _db.StoreSettings.AsNoTracking().FirstOrDefaultAsync(s => s.id == 1) ?? throw NotFoundException.ForEntity(nameof(StoreSetting));

            return new StoreSettingsDto
            {
                General = SettingMapper.ToGeneral(row),
                Company = SettingMapper.ToCompany(row),
                Inventory = SettingMapper.ToInventory(row),
                Payments = SettingMapper.ToPayments(row)
            };
        }

        public async Task<SettingOptionsDto> OptionsAsync()
        {
            var current = await _db.StoreSettings.AsNoTracking().Where(s => s.id == 1).Select(s => s.TimeZone).FirstOrDefaultAsync();

            return new SettingOptionsDto
            {
                DateFormats = SettingValues.DateFormatOptions(),
                TimeFormats = SettingValues.TimeFormatOptions(),
                TimeZones = SettingValues.TimeZoneOptions(current),
                Currencies = SettingValues.Currencies.ToList()
            };
        }

        public async Task<PublicSettingsDto> PublicAsync()
        {
            var row = await _db.StoreSettings.AsNoTracking().FirstOrDefaultAsync(s => s.id == 1) ?? throw NotFoundException.ForEntity(nameof(StoreSetting));
            var snapshot = new StoreSettingsSnapshot
            {
                CashOnDeliveryEnabled = row.CashOnDeliveryEnabled,
                CashEnabled = row.CashEnabled,
                BankTransferEnabled = row.BankTransferEnabled,
                GCashEnabled = row.GCashEnabled,
                MayaEnabled = row.MayaEnabled,
                OtherEnabled = row.OtherEnabled
            };

            return new PublicSettingsDto
            {
                StoreName = row.StoreName,
                Tagline = row.Tagline,
                StoreUrl = row.StoreUrl,
                Company = new PublicCompanyDto
                {
                    Name = row.CompanyName,
                    Address = row.CompanyAddress,
                    City = row.CompanyCity,
                    Region = row.CompanyRegion,
                    Country = row.CompanyCountry,
                    PostalCode = row.CompanyPostalCode,
                    Phone = row.CompanyPhone
                },
                DateFormat = row.DateFormat,
                TimeFormat = row.TimeFormat,
                CurrencyCode = row.CurrencyCode,
                PaymentMethods = Enum.GetValues<PaymentMethod>().Where(snapshot.IsPaymentEnabled).Select(m => (int)m).ToList()
            };
        }
    }
}
