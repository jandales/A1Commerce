namespace A1Commerce.Core.DTO
{
    public class CustomerSession
    {
        public string TokenType { get; set; } = "Bearer";
        public string AccessToken { get; set; } = string.Empty;
        public DateTime AccessTokenExpiresAt { get; set; }
        public string RefreshToken { get; set; } = string.Empty;
        public DateTime RefreshTokenExpiresAt { get; set; }
        public CustomerSummary Customer { get; set; } = new();
    }
}
