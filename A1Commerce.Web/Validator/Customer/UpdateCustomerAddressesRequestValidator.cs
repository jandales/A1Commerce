using A1Commerce.Core.DTO;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    public class UpdateCustomerAddressesRequestValidator : AbstractValidator<UpdateCustomerAddressesRequest>
    {
        public UpdateCustomerAddressesRequestValidator()
        {
            RuleFor(x => x.Addresses).NotNull().Must(a => a.Count <= UpdateCustomerRequestValidator.MaxAddresses).WithMessage($"Keep it to {UpdateCustomerRequestValidator.MaxAddresses} addresses or fewer.");
            RuleForEach(x => x.Addresses).SetValidator(new CustomerAddressDtoValidator());
        }
    }
}
