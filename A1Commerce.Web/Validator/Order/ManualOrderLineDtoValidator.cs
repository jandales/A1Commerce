using A1Commerce.Core.DTO;
using A1Commerce.Core.Enums;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    public class ManualOrderLineDtoValidator : AbstractValidator<ManualOrderLineDto>
    {
        public ManualOrderLineDtoValidator()
        {
            RuleFor(x => x.ProductId).GreaterThan(0);
            RuleFor(x => x.Quantity).InclusiveBetween(1, 1000);
        }
    }
}
