using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.DTO;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    public class InventorySettingsDtoValidator : AbstractValidator<InventorySettingsDto>
    {
        public InventorySettingsDtoValidator()
        {
            RuleFor(x => x.IntConcurrencyId).NotNull();
            RuleFor(x => x.LowStockThreshold).InclusiveBetween(0, 1000);
        }
    }
}
