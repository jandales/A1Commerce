namespace A1Commerce.Core.DTO
{
    public class GeneralSettingsDto
    {
        public string StoreName { get; set; } = string.Empty;
        public string? Tagline { get; set; }
        public string? StoreUrl { get; set; }
        public string? StoreEmail { get; set; }
        public string TimeZone { get; set; } = string.Empty;
        public string DateFormat { get; set; } = string.Empty;
        public string TimeFormat { get; set; } = string.Empty;
        public string CurrencyCode { get; set; } = string.Empty;
        public int? IntConcurrencyId { get; set; }
    }
}
