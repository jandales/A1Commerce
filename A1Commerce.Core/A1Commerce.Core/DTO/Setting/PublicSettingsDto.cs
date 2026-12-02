namespace A1Commerce.Core.DTO
{
    public class PublicSettingsDto
    {
        public string StoreName { get; set; } = string.Empty;
        public string? Tagline { get; set; }
        public string? StoreUrl { get; set; }
        public PublicCompanyDto Company { get; set; } = new();
        public string DateFormat { get; set; } = string.Empty;
        public string TimeFormat { get; set; } = string.Empty;
        public string CurrencyCode { get; set; } = string.Empty;
        public List<int> PaymentMethods { get; set; } = new();
    }
}
