using A1Commerce.Core.Enums;
using A1Commerce.Core.Exceptions;

namespace A1Commerce.BusinessLayer.Implementation.Payments
{
    public sealed class CodPaymentProvider : IPaymentProvider
    {
        private readonly IStoreSettings _settings;

        public CodPaymentProvider(IStoreSettings settings)
        {
            _settings = settings;
        }

        public PaymentMethod Method
        {
            get { return PaymentMethod.CashOnDelivery; }
        }

        public PaymentProviderType Provider
        {
            get { return PaymentProviderType.None; }
        }

        public async Task EnsureAvailableAsync()
        {
            if (!(await _settings.GetAsync()).CashOnDeliveryEnabled)
                throw new ConflictException("Cash on delivery is not available.").WithKey("checkout.cod_unavailable");
        }

        public Task<ProviderPayment> CreateAsync(ProviderPaymentRequest request, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new ProviderPayment(PaymentStatus.Pending, null, null));
        }

        public Task<ProviderPaymentState> CaptureAsync(string providerPaymentId, CancellationToken cancellationToken = default)
        {
            throw NotSupported();
        }

        public Task<ProviderPaymentState> GetStatusAsync(string providerPaymentId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new ProviderPaymentState(ProviderPaymentOutcome.Open));
        }

        public Task CancelAsync(string? providerPaymentId, CancellationToken cancellationToken = default)
        {
            throw NotSupported();
        }

        public Task<ProviderRefund> RefundAsync(ProviderRefundRequest request, CancellationToken cancellationToken = default)
        {
            throw NotSupported();
        }

        private static AppException NotSupported()
        {
            return new ConflictException("Cash on delivery payments are handled by the store staff.").WithKey("payments.not_supported");
        }
    }
}
