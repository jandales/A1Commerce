using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Web.Validator.Base;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    public class VerifyCustomerEmailRequestValidator : AbstractValidator<VerifyCustomerEmailRequest>
    {
        public VerifyCustomerEmailRequestValidator()
        {
            RuleFor(x => x.Email).NotEmpty().MaximumLength(256);
            RuleFor(x => x.Token).NotEmpty().MaximumLength(512);
        }
    }
}
