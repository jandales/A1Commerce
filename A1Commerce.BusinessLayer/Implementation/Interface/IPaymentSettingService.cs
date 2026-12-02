using A1Commerce.Core.DTO;

namespace A1Commerce.BusinessLayer.Implementation
{
    public interface IPaymentSettingService
    {
        Task<PaymentSettingsDto> SaveAsync(PaymentSettingsDto request);
    }
}
