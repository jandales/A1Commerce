namespace A1Commerce.Core.DTO
{
    public class UpdateCustomerRequest
    {
        public string Name { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public List<CustomerAddressDto> Addresses { get; set; } = new();
    }
}
