using A1Commerce.Core.DTO;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    public class StoreCouponRequestValidator : AbstractValidator<StoreCouponRequest>
    {
        public StoreCouponRequestValidator()
        {
            RuleFor(x => x.Code).NotEmpty().WithMessage("Enter a coupon code.").MaximumLength(40);
            RuleFor(x => x.Lines).NotNull().Must(l => l.Count >= 1 && l.Count <= 50).WithMessage("Your bag must hold between 1 and 50 items.");
            RuleForEach(x => x.Lines).ChildRules(line =>
            {
                line.RuleFor(l => l.ProductId).GreaterThan(0);
                line.RuleFor(l => l.Quantity).InclusiveBetween(1, 99);
            });
        }
    }
}
