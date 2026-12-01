using A1Commerce.Core.Enums;
using A1Commerce.Core.Entities;
using A1Commerce.Web.Validator.Base;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    /// <summary>
    /// Rules for creating and updating a draft receipt. A draft may have no lines (posting checks that).
    /// StockReceiptBusinessLayer checks that the vendor and products exist and that the vendor is active.
    /// </summary>
    public class StockReceiptValidator : BaseValidator<StockReceipt>
    {
        public StockReceiptValidator()
        {
            // Lengths must match StockReceiptMap.
            RuleFor(x => x.Reference).MaximumLength(100);
            RuleFor(x => x.Note).MaximumLength(2000);

            RuleFor(x => x.SourceType).IsInEnum();

            RuleFor(x => x.Reference)
                .NotEmpty().WithMessage("Enter the purchase order number.")
                .When(x => x.SourceType == ReceiptSourceType.PurchaseOrder);

            RuleFor(x => x.VendorId!.Value)
                .GreaterThan(0)
                .OverridePropertyName(nameof(StockReceipt.VendorId))
                .When(x => x.VendorId.HasValue);

            // Not sent (default) means today. Server time zone, like that default.
            RuleFor(x => x.ReceivedAt)
                .Must(date => date <= DateOnly.FromDateTime(DateTime.Now))
                .WithMessage("The received date cannot be in the future.")
                .When(x => x.ReceivedAt != default);

            RuleForEach(x => x.Lines).SetValidator(new StockReceiptItemValidator());

            RuleFor(x => x.Lines)
                .Must(lines => lines.GroupBy(l => (l.ProductId, l.ProductAttributeId, l.ProductAttributeValueId)).All(g => g.Count() == 1))
                .WithMessage("A product variant can be on a receipt only once; merge the quantities into one line.");
        }
    }
}
