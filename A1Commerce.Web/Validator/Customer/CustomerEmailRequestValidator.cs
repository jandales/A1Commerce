using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Web.Validator.Base;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    public class CustomerEmailRequestValidator : AbstractValidator<CustomerEmailRequest>
    {
        public CustomerEmailRequestValidator() => RuleFor(x => x.Email).NotEmpty().MaximumLength(256);
    }
}
