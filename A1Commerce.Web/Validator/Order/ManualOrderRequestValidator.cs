using A1Commerce.Core.DTO;
using A1Commerce.Core.Enums;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    public class ManualOrderRequestValidator : AbstractValidator<ManualOrderRequest>
    {
        public const int MaxBackdateDays = 30;

        public ManualOrderRequestValidator()
        {
            RuleFor(x => x.Address).NotNull().SetValidator(new OrderAddressDtoValidator());
            RuleFor(x => x.Lines).NotNull().Must(l => l.Count >= 1 && l.Count <= 50).WithMessage("Add between 1 and 50 items.");
            RuleForEach(x => x.Lines).SetValidator(new ManualOrderLineDtoValidator());
            RuleFor(x => x.ShippingMethodId).GreaterThan(0);
            RuleFor(x => x.ShippingCharge).InclusiveBetween(0, 100000);
            RuleFor(x => x.DiscountValue).InclusiveBetween(0, 1000000);
            RuleFor(x => x.DiscountType).NotNull().IsInEnum().When(x => x.DiscountValue > 0);
            RuleFor(x => x.DiscountValue).LessThanOrEqualTo(100).When(x => x.DiscountType == DiscountType.Percent);
            RuleFor(x => x.Payment).NotNull().SetValidator(new ManualOrderPaymentDtoValidator());
            RuleFor(x => x.Channel).IsInEnum().NotEqual(OrderChannel.Website).WithMessage("A manual order cannot come from the website.");
            RuleFor(x => x.OrderDate)
                .Must(d => d!.Value.Date <= DateTime.UtcNow.Date.AddDays(1))
                .WithMessage("The order date cannot be in the future.")
                .Must(d => d!.Value.Date >= DateTime.UtcNow.Date.AddDays(-MaxBackdateDays))
                .WithMessage($"The order date can be at most {MaxBackdateDays} days ago.")
                .When(x => x.OrderDate.HasValue);
            RuleFor(x => x.Note).MaximumLength(2000);
        }
    }
}
