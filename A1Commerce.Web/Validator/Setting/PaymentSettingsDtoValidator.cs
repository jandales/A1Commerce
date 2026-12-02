using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.DTO;
using FluentValidation;

namespace A1Commerce.Web.Validator
{
    public class PaymentSettingsDtoValidator : AbstractValidator<PaymentSettingsDto>
    {
        public PaymentSettingsDtoValidator()
        {
            RuleFor(x => x.IntConcurrencyId).NotNull();
            RuleFor(x => x)
                .Must(x => x.CashOnDeliveryEnabled || x.CashEnabled || x.BankTransferEnabled || x.GCashEnabled || x.MayaEnabled || x.OtherEnabled)
                .WithName("Payments")
                .WithMessage("Keep at least one payment method turned on.");
        }
    }
}
