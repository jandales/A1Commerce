using A1Commerce.BusinessLayer.Implementation.Payments;
using A1Commerce.Core.Enums;

namespace A1Commerce.BusinessLayer.Implementation
{
    public interface IPaymentProvider
    {
        PaymentMethod Method { get; }

        PaymentProviderType Provider { get; }

        Task EnsureAvailableAsync();

        Task<ProviderPayment> CreateAsync(ProviderPaymentRequest request, CancellationToken cancellationToken = default);

        Task<ProviderPaymentState> CaptureAsync(string providerPaymentId, CancellationToken cancellationToken = default);

        Task<ProviderPaymentState> GetStatusAsync(string providerPaymentId, CancellationToken cancellationToken = default);

        Task CancelAsync(string? providerPaymentId, CancellationToken cancellationToken = default);

        Task<ProviderRefund> RefundAsync(ProviderRefundRequest request, CancellationToken cancellationToken = default);
    }
}
