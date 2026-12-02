using A1Commerce.Core.DTO;
using A1Commerce.Core.Enums;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    public class ManualOrderPaymentDtoValidator : AbstractValidator<ManualOrderPaymentDto>
    {
        public ManualOrderPaymentDtoValidator()
        {
            RuleFor(x => x.Method).IsInEnum();
            RuleFor(x => x.Status).IsInEnum();
            RuleFor(x => x.Reference).MaximumLength(100);
            RuleFor(x => x.Status)
                .Must(s => s == PaymentStatus.Pending)
                .When(x => x.Method == PaymentMethod.CashOnDelivery)
                .WithMessage("Cash on delivery is pending until it is delivered.");
            RuleFor(x => x.Status)
                .Must(s => s != PaymentStatus.Pending)
                .When(x => x.Method != PaymentMethod.CashOnDelivery)
                .WithMessage("Choose Paid or Awaiting payment.");
        }
    }
}
