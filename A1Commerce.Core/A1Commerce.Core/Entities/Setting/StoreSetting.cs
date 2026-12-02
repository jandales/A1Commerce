namespace A1Commerce.Core.Entities
{
    public class StoreSetting : BaseEntity
    {
        public string StoreName { get; set; } = "A1Commerce";
        public string? Tagline { get; set; }
        public string? StoreUrl { get; set; }
        public string? StoreEmail { get; set; }
        public string TimeZone { get; set; } = "Asia/Manila";
        public string DateFormat { get; set; } = "d MMM yyyy";
        public string TimeFormat { get; set; } = "12h";
        public string CurrencyCode { get; set; } = "USD";

        public string? CompanyName { get; set; }
        public string? CompanyAddress { get; set; }
        public string? CompanyCity { get; set; }
        public string? CompanyRegion { get; set; }
        public string? CompanyCountry { get; set; }
        public string? CompanyPostalCode { get; set; }
        public string? CompanyPhone { get; set; }

        public int LowStockThreshold { get; set; } = 5;

        public bool CashOnDeliveryEnabled { get; set; } = true;
        public bool CashEnabled { get; set; } = true;
        public bool BankTransferEnabled { get; set; } = true;
        public bool GCashEnabled { get; set; } = true;
        public bool MayaEnabled { get; set; } = true;
        public bool OtherEnabled { get; set; } = true;
    }
}
