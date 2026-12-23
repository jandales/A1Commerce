using A1Commerce.Core.DTO;
using A1Commerce.Core.Enums;

namespace A1Commerce.BusinessLayer.Implementation
{
    public interface IPaymentService
    {
        Task EnsureAvailableAsync(PaymentMethod method);

        Task<PaymentResult> CreatePaymentAsync(PaymentRequest request, CancellationToken cancellationToken = default);

        Task<PaymentDetailsDto> GetAsync(int id, int? customerId, CancellationToken cancellationToken = default);

        Task<List<PaymentDetailsDto>> GetByOrderAsync(int orderId, int? customerId, CancellationToken cancellationToken = default);

        Task<PaymentResult> CaptureAsync(int id, int? customerId, CancellationToken cancellationToken = default);

        Task<PaymentResult> CancelAsync(int id, int? customerId, CancellationToken cancellationToken = default);

        Task<PaymentResult> RetryAsync(int id, int? customerId, CancellationToken cancellationToken = default);

        Task<PaymentDetailsDto> RefundAsync(int id, RefundPaymentRequest request, CancellationToken cancellationToken = default);

        Task<bool> SyncAsync(PaymentProviderType provider, string providerPaymentId, bool capture, CancellationToken cancellationToken = default);

        Task<bool> RecordRefundAsync(PaymentProviderType provider, string captureId, string refundId, string? reference, decimal amount, CancellationToken cancellationToken = default);
    }
}
