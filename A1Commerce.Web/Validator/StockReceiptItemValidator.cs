using A1Commerce.Core.Entities;
using A1Commerce.Web.Validator.Base;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    /// <summary>Rules for one line sent inside a stock receipt (see StockReceiptValidator).</summary>
    public class StockReceiptItemValidator : BaseValidator<StockReceiptItem>
    {
        public StockReceiptItemValidator()
        {
            RuleFor(x => x.ProductId).GreaterThan(0).WithMessage("A product is required.");

            RuleFor(x => x.ProductAttributeId!.Value).GreaterThan(0)
                .OverridePropertyName(nameof(StockReceiptItem.ProductAttributeId))
                .When(x => x.ProductAttributeId.HasValue);

            RuleFor(x => x.ProductAttributeValueId!.Value).GreaterThan(0)
                .OverridePropertyName(nameof(StockReceiptItem.ProductAttributeValueId))
                .When(x => x.ProductAttributeValueId.HasValue);

            RuleFor(x => x.QtyReceived).GreaterThanOrEqualTo(1);

            RuleFor(x => x.QtyDamaged).GreaterThanOrEqualTo(0);

            RuleFor(x => x.QtyDamaged)
                .LessThanOrEqualTo(x => x.QtyReceived)
                .WithMessage("Damaged units cannot be more than the units received.");

            RuleFor(x => x.UnitCost!.Value)
                .GreaterThanOrEqualTo(0)
                .PrecisionScale(18, 2, ignoreTrailingZeros: true)
                .OverridePropertyName(nameof(StockReceiptItem.UnitCost))
                .When(x => x.UnitCost.HasValue);
        }
    }
}
