using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.DTO;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    public class GeneralSettingsDtoValidator : AbstractValidator<GeneralSettingsDto>
    {
        public GeneralSettingsDtoValidator()
        {
            RuleFor(x => x.IntConcurrencyId).NotNull();
            RuleFor(x => x.StoreName).NotEmpty().MaximumLength(100);
            RuleFor(x => x.Tagline).MaximumLength(200);
            RuleFor(x => x.StoreUrl).MaximumLength(200)
                .Must(v => Uri.TryCreate(v, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                .When(x => !string.IsNullOrWhiteSpace(x.StoreUrl))
                .WithMessage("Enter a full web address, like https://shop.example.com.");
            RuleFor(x => x.StoreEmail).MaximumLength(256).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.StoreEmail));
            RuleFor(x => x.TimeZone).NotEmpty().MaximumLength(64).Must(SettingValues.IsTimeZone).WithMessage("Choose a time zone from the list.");
            RuleFor(x => x.DateFormat).Must(SettingValues.IsDateFormat).WithMessage("Choose a date format from the list.");
            RuleFor(x => x.TimeFormat).Must(SettingValues.IsTimeFormat).WithMessage("Choose a time format from the list.");
            RuleFor(x => x.CurrencyCode).Must(SettingValues.IsCurrency).WithMessage("Choose a currency from the list.");
        }
    }
}
