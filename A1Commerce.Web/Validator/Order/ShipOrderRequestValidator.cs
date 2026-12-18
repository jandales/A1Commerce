using A1Commerce.Core.DTO;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    public class ShipOrderRequestValidator : AbstractValidator<ShipOrderRequest>
    {
        public ShipOrderRequestValidator()
        {
            RuleFor(x => x.CourierId).GreaterThan(0).When(x => x.CourierId.HasValue);
            RuleFor(x => x.TrackingNumber).MaximumLength(100);
        }
    }
}
