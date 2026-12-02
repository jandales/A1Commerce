using A1Commerce.Core.DTO;
using A1Commerce.Core.Enums;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    public class CancelOrderRequestValidator : AbstractValidator<CancelOrderRequest>
    {
        public CancelOrderRequestValidator()
        {
            RuleFor(x => x.Note).MaximumLength(1000);
        }
    }
}
