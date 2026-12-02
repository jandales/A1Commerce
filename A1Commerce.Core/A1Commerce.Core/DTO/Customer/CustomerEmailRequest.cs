namespace A1Commerce.Core.DTO
{
    public class CustomerEmailRequest
    {
        private string _email = string.Empty;
        public string Email { get => _email; set => _email = value?.Trim() ?? string.Empty; }
    }
}
