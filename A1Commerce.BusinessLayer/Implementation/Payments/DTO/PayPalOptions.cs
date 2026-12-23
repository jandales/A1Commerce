namespace A1Commerce.BusinessLayer.Implementation.Payments
{
    public sealed class PayPalOptions
    {
        public const string SectionName = "PayPal";

        public string ClientId { get; set; } = string.Empty;

        public string ClientSecret { get; set; } = string.Empty;

        public string WebhookId { get; set; } = string.Empty;

        public string ReturnUrl { get; set; } = string.Empty;

        public string CancelUrl { get; set; } = string.Empty;

        public string Environment { get; set; } = "Sandbox";

        public int UnpaidOrderMinutes { get; set; } = 60;

        public bool IsConfigured => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);

        public bool IsLive => string.Equals(Environment, "Live", StringComparison.OrdinalIgnoreCase);

        public string BaseUrl => IsLive ? "https://api-m.paypal.com" : "https://api-m.sandbox.paypal.com";
    }
}
