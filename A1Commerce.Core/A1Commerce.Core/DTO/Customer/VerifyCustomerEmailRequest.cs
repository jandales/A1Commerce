namespace A1Commerce.Core.DTO
{
    public class VerifyCustomerEmailRequest
    {
        private string _email = string.Empty;
        public string Email { get => _email; set => _email = value?.Trim() ?? string.Empty; }
        public string Token { get; set; } = string.Empty;
    }
}
