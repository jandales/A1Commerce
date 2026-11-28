using A1Commerce.Core.Entities;
using A1Commerce.Web.Validator.Base;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    /// <summary>Rules for creating and updating a vendor. Name uniqueness is left to the unique index (409).</summary>
    public class VendorValidator : BaseValidator<Vendor>
    {
        public VendorValidator()
        {
            // Lengths must match VendorMap.
            RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
            RuleFor(x => x.ContactPerson).MaximumLength(200);
            RuleFor(x => x.Email).MaximumLength(200).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
            RuleFor(x => x.Phone).MaximumLength(50);
            RuleFor(x => x.Address).MaximumLength(500);
            RuleFor(x => x.Note).MaximumLength(2000);
        }
    }
}
