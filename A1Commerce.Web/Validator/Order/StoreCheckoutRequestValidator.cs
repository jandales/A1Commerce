using A1Commerce.Core.DTO;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    public class StoreCheckoutRequestValidator : AbstractValidator<StoreCheckoutRequest>
    {
        public StoreCheckoutRequestValidator()
        {
            RuleFor(x => x.Address).NotNull().SetValidator(new OrderAddressDtoValidator());
            RuleFor(x => x.ShippingMethodId).GreaterThan(0).WithMessage("Choose a delivery option.");
            RuleFor(x => x.CouponCode).MaximumLength(40);
            RuleFor(x => x.Lines).NotNull().Must(l => l.Count >= 1 && l.Count <= 50).WithMessage("Your bag must hold between 1 and 50 items.");
            RuleForEach(x => x.Lines).ChildRules(line =>
            {
                line.RuleFor(l => l.ProductId).GreaterThan(0);
                line.RuleFor(l => l.Quantity).InclusiveBetween(1, 99);
                line.RuleFor(l => l.ValueIds).NotNull().Must(v => v.Count <= 2).WithMessage("A product has at most two options.");
            });
        }
    }
}
