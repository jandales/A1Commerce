using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Web.Validator.Base;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    public class CouponValidator : BaseValidator<Coupon>
    {
        public CouponValidator()
        {
            RuleFor(x => x.Code).NotEmpty().MaximumLength(40).Matches("^[A-Za-z0-9_-]+$").WithMessage("Use letters, digits, hyphens and underscores only.");
            RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
            RuleFor(x => x.Description).MaximumLength(500);
            RuleFor(x => x.Type).IsInEnum();
            RuleFor(x => x.Amount).GreaterThan(0).LessThanOrEqualTo(1000000);
            RuleFor(x => x.Amount).LessThanOrEqualTo(100).When(x => x.Type == CouponType.Percent).WithMessage("A percentage cannot be over 100.");
            RuleFor(x => x.MinSpend).InclusiveBetween(0, 1000000);
            RuleFor(x => x.MaxDiscount).InclusiveBetween(0, 1000000);
            RuleFor(x => x.UsageLimit).GreaterThanOrEqualTo(0);
            RuleFor(x => x.PerCustomerLimit).GreaterThanOrEqualTo(0);
            RuleFor(x => x.ExpiresAt).GreaterThan(x => x.StartsAt).When(x => x.StartsAt != null && x.ExpiresAt != null).WithMessage("The coupon must expire after it starts.");
        }
    }
}
