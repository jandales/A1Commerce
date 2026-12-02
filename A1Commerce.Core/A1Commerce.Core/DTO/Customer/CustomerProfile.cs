namespace A1Commerce.Core.DTO
{
    public class CustomerProfile
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public bool EmailVerified { get; set; }
        public string? Phone { get; set; }
        public List<CustomerAddressDto> Addresses { get; set; } = new();
    }
}
