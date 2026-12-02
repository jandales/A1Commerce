namespace A1Commerce.Core.DTO
{
    public class UpdateCustomerAddressesRequest
    {
        public List<CustomerAddressDto> Addresses { get; set; } = new();
    }
}
