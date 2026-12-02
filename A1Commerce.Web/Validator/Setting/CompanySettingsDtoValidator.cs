using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.DTO;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    public class CompanySettingsDtoValidator : AbstractValidator<CompanySettingsDto>
    {
        public CompanySettingsDtoValidator()
        {
            RuleFor(x => x.IntConcurrencyId).NotNull();
            RuleFor(x => x.CompanyName).MaximumLength(150);
            RuleFor(x => x.CompanyAddress).MaximumLength(200);
            RuleFor(x => x.CompanyCity).MaximumLength(100);
            RuleFor(x => x.CompanyRegion).MaximumLength(100);
            RuleFor(x => x.CompanyCountry).MaximumLength(100);
            RuleFor(x => x.CompanyPostalCode).MaximumLength(20);
            RuleFor(x => x.CompanyPhone).MaximumLength(50);
        }
    }
}
