using A1Commerce.Core.DTO;
using A1Commerce.Core.Enums;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    public class OrderRequestValidator : AbstractValidator<OrderRequest>
    {
        public const int MaxBackdateDays = 30;

        public OrderRequestValidator()
        {
            RuleFor(x => x.Address).NotNull().SetValidator(new OrderAddressDtoValidator());
            RuleFor(x => x.Lines).NotNull().Must(l => l.Count >= 1 && l.Count <= 50).WithMessage("Add between 1 and 50 items.");
            RuleForEach(x => x.Lines).ChildRules(line =>
            {
                line.RuleFor(l => l.ProductId).GreaterThan(0);
                line.RuleFor(l => l.Quantity).InclusiveBetween(1, 1000);
                line.RuleFor(l => l.ValueIds).NotNull().Must(v => v.Count <= 2).WithMessage("A product has at most two options.");
            });
            RuleFor(x => x.ShippingMethodId).GreaterThan(0);
            RuleFor(x => x.ShippingCharge).InclusiveBetween(0, 100000);
            RuleFor(x => x.DiscountValue).InclusiveBetween(0, 1000000);
            RuleFor(x => x.DiscountType).NotNull().IsInEnum().When(x => x.DiscountValue > 0);
            RuleFor(x => x.DiscountValue).LessThanOrEqualTo(100).When(x => x.DiscountType == DiscountType.Percent);
            RuleFor(x => x.PaymentMethod).NotNull().IsInEnum();
            RuleFor(x => x.PaymentStatus).IsInEnum();
            RuleFor(x => x.PaymentReference).MaximumLength(100);
            RuleFor(x => x.PaymentStatus)
                .Must(s => s == PaymentStatus.Pending)
                .When(x => x.PaymentStatus != null && x.PaymentMethod == PaymentMethod.CashOnDelivery)
                .WithMessage("Cash on delivery is pending until it is delivered.");
            RuleFor(x => x.PaymentStatus)
                .Must(s => s != PaymentStatus.Pending)
                .When(x => x.PaymentStatus != null && x.PaymentMethod != PaymentMethod.CashOnDelivery)
                .WithMessage("Choose Paid or Awaiting payment.");
            RuleFor(x => x.Channel).NotNull().IsInEnum().NotEqual(OrderChannel.Website).WithMessage("A manual order cannot come from the website.");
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
