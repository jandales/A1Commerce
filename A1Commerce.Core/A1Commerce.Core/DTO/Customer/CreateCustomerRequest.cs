namespace A1Commerce.Core.DTO
{
    public class CreateCustomerRequest
    {
        private string _email = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Email { get => _email; set => _email = value?.Trim() ?? string.Empty; }
        public string? Phone { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
