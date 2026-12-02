using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.DTO;
using Microsoft.Extensions.Caching.Memory;

namespace A1Commerce.BusinessLayer.Implementation
{
    public class PaymentSettingService : StoreSettingSaveBase, IPaymentSettingService
    {
        public PaymentSettingService(IRepository repository, IMemoryCache cache) : base(repository, cache)
        {
        }

        public async Task<PaymentSettingsDto> SaveAsync(PaymentSettingsDto request)
        {
            var row = await SaveAsync(request.IntConcurrencyId, r =>
            {
                r.CashOnDeliveryEnabled = request.CashOnDeliveryEnabled;
                r.CashEnabled = request.CashEnabled;
                r.BankTransferEnabled = request.BankTransferEnabled;
                r.GCashEnabled = request.GCashEnabled;
                r.MayaEnabled = request.MayaEnabled;
                r.OtherEnabled = request.OtherEnabled;
            });

            return SettingMapper.ToPayments(row);
        }
    }
}
