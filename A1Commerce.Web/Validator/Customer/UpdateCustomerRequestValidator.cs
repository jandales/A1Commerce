using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Web.Validator.Base;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    public class UpdateCustomerRequestValidator : AbstractValidator<UpdateCustomerRequest>
    {
        public const int MaxAddresses = 10;

        public UpdateCustomerRequestValidator()
        {
            RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
            RuleFor(x => x.Phone).MaximumLength(50);
            RuleFor(x => x.Addresses).NotNull().Must(a => a.Count <= MaxAddresses).WithMessage($"Keep it to {MaxAddresses} addresses or fewer.");
            RuleForEach(x => x.Addresses).SetValidator(new CustomerAddressDtoValidator());
        }
    }
}
