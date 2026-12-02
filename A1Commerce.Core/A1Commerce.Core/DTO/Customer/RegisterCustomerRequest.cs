namespace A1Commerce.Core.DTO
{
    public class RegisterCustomerRequest
    {
        private string _email = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Email { get => _email; set => _email = value?.Trim() ?? string.Empty; }
        public string Password { get; set; } = string.Empty;
    }
}
