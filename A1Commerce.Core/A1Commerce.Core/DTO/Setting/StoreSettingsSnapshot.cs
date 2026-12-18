using A1Commerce.Core.Enums;

namespace A1Commerce.Core.DTO
{
    public sealed class StoreSettingsSnapshot
    {
        public string StoreName { get; init; } = "A1Commerce";
        public string? Tagline { get; init; }
        public string? StoreUrl { get; init; }
        public string? StoreEmail { get; init; }
        public string TimeZone { get; init; } = "Asia/Manila";
        public string DateFormat { get; init; } = "d MMM yyyy";
        public string TimeFormat { get; init; } = "12h";
        public string CurrencyCode { get; init; } = "USD";
        public string? CompanyName { get; init; }
        public string? CompanyAddress { get; init; }
        public string? CompanyCity { get; init; }
        public string? CompanyRegion { get; init; }
        public string? CompanyCountry { get; init; }
        public string? CompanyPostalCode { get; init; }
        public string? CompanyPhone { get; init; }
        public int LowStockThreshold { get; init; } = 5;
        public bool CashOnDeliveryEnabled { get; init; } = true;
        public bool CashEnabled { get; init; } = true;
        public bool BankTransferEnabled { get; init; } = true;
        public bool GCashEnabled { get; init; } = true;
        public bool MayaEnabled { get; init; } = true;
        public bool OtherEnabled { get; init; } = true;

        public bool IsPaymentEnabled(PaymentMethod method) => method switch
        {
            PaymentMethod.CashOnDelivery => CashOnDeliveryEnabled,
            PaymentMethod.Cash => CashEnabled,
            PaymentMethod.BankTransfer => BankTransferEnabled,
            PaymentMethod.GCash => GCashEnabled,
            PaymentMethod.PayPal => false,
            PaymentMethod.Maya => MayaEnabled,
            _ => OtherEnabled
        };
    }
}
