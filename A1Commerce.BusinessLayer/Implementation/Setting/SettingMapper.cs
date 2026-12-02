using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;

namespace A1Commerce.BusinessLayer.Implementation
{
    internal static class SettingMapper
    {
        public static GeneralSettingsDto ToGeneral(StoreSetting r) => new()
        {
            StoreName = r.StoreName, Tagline = r.Tagline, StoreUrl = r.StoreUrl, StoreEmail = r.StoreEmail, TimeZone = r.TimeZone,
            DateFormat = r.DateFormat, TimeFormat = r.TimeFormat, CurrencyCode = r.CurrencyCode, IntConcurrencyId = r.intConcurrencyId
        };

        public static CompanySettingsDto ToCompany(StoreSetting r) => new()
        {
            CompanyName = r.CompanyName, CompanyAddress = r.CompanyAddress, CompanyCity = r.CompanyCity, CompanyRegion = r.CompanyRegion,
            CompanyCountry = r.CompanyCountry, CompanyPostalCode = r.CompanyPostalCode, CompanyPhone = r.CompanyPhone, IntConcurrencyId = r.intConcurrencyId
        };

        public static InventorySettingsDto ToInventory(StoreSetting r) => new() { LowStockThreshold = r.LowStockThreshold, IntConcurrencyId = r.intConcurrencyId };

        public static PaymentSettingsDto ToPayments(StoreSetting r) => new()
        {
            CashOnDeliveryEnabled = r.CashOnDeliveryEnabled, CashEnabled = r.CashEnabled, BankTransferEnabled = r.BankTransferEnabled,
            GCashEnabled = r.GCashEnabled, MayaEnabled = r.MayaEnabled, OtherEnabled = r.OtherEnabled, IntConcurrencyId = r.intConcurrencyId
        };
    }
}
