using A1Commerce.Core.Entities;
using A1Commerce.Web.Validator.Base;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    public class CourierValidator : BaseValidator<Courier>
    {
        public CourierValidator()
        {
            RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
            RuleFor(x => x.TrackingLink)
                .MaximumLength(500)
                .Must(l => string.IsNullOrWhiteSpace(l) || Uri.TryCreate(l.Replace("{tracking}", "x"), UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps))
                .WithMessage("Enter a full web address starting with http:// or https://.");
            RuleFor(x => x.Position).GreaterThanOrEqualTo(0);
        }
    }
}
