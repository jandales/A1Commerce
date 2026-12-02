using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Web.Validator.Base;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    public class RefreshCustomerRequestValidator : AbstractValidator<RefreshCustomerRequest>
    {
        public RefreshCustomerRequestValidator() => RuleFor(x => x.RefreshToken).NotEmpty().MaximumLength(512);
    }
}
