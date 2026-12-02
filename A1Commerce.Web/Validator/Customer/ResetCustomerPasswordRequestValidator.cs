using A1Commerce.Core.DTO;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    public class ResetCustomerPasswordRequestValidator : AbstractValidator<ResetCustomerPasswordRequest>
    {
        public ResetCustomerPasswordRequestValidator()
        {
            RuleFor(x => x.Email).NotEmpty().MaximumLength(256);
            RuleFor(x => x.Token).NotEmpty().MaximumLength(512);
            RuleFor(x => x.NewPassword).NotEmpty().MaximumLength(1024);
        }
    }
}
