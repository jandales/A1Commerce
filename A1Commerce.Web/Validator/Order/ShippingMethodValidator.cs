using A1Commerce.Core.Entities;
using A1Commerce.Web.Validator.Base;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    public class ShippingMethodValidator : BaseValidator<ShippingMethod>
    {
        public ShippingMethodValidator()
        {
            RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
            RuleFor(x => x.Fee).InclusiveBetween(0, 100000);
        }
    }
}
