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
            RuleFor(x => x.Position).GreaterThanOrEqualTo(0);
            RuleFor(x => x.TrackingLink).MaximumLength(500)
                .Must(IsWebAddress)
                .When(x => !string.IsNullOrWhiteSpace(x.TrackingLink))
                .WithMessage("Enter a full web address, like https://track.example.com.");
        }

        private static bool IsWebAddress(string? value)
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
                return false;

            return uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps;
        }
    }
}
