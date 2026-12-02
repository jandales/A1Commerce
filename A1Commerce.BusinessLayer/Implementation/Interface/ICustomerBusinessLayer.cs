using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;

namespace A1Commerce.BusinessLayer.Implementation
{
    public interface ICustomerBusinessLayer : IBusinessLayer<Customer>
    {
        Task<CustomerProfile> GetMeAsync(int customerId);

        Task<CustomerProfile> UpdateMeAsync(int customerId, UpdateCustomerRequest request);

        Task<List<CustomerAddressDto>> GetAddressesAsync(int customerId);

        Task<List<CustomerAddressDto>> SaveAddressesAsync(int customerId, List<CustomerAddressDto> addresses);
    }
}
