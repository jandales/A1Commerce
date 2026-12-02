using A1Commerce.Core.DTO;
using A1Commerce.Core.Enums;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    public class MarkOrderPaidRequestValidator : AbstractValidator<MarkOrderPaidRequest>
    {
        public MarkOrderPaidRequestValidator()
        {
            RuleFor(x => x.Method).IsInEnum().NotEqual(PaymentMethod.CashOnDelivery).WithMessage("Choose how the customer paid.");
            RuleFor(x => x.Reference).MaximumLength(100);
        }
    }
}
