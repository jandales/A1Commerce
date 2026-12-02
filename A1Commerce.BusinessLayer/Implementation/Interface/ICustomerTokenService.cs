using A1Commerce.Core.DTO;

namespace A1Commerce.BusinessLayer.Implementation
{
    public interface ICustomerTokenService
    {
        CustomerAccessToken Create(int customerId, string name, string email);
    }
}
