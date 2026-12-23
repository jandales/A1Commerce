using A1Commerce.BusinessLayer.Implementation.Payments;

namespace A1Commerce.BusinessLayer.Implementation
{
    public interface IPayPalClient
    {
        bool IsConfigured { get; }

        string ClientId { get; }

        Task<string> CreateOrderAsync(PayPalOrderInput input, CancellationToken cancellationToken = default);

        Task<PayPalCreatedOrder> CreateCheckoutOrderAsync(PayPalOrderInput input, string requestId, CancellationToken cancellationToken = default);

        Task<PayPalCapture> CaptureOrderAsync(string payPalOrderId, CancellationToken cancellationToken = default);

        Task<PayPalOrder?> GetOrderAsync(string payPalOrderId, CancellationToken cancellationToken = default);

        Task RefundCaptureAsync(string captureId, CancellationToken cancellationToken = default);

        Task<PayPalRefund> RefundAsync(string captureId, decimal amount, string currency, string requestId, string? note, CancellationToken cancellationToken = default);

        Task<bool> VerifyWebhookAsync(PayPalWebhookHeaders headers, string body, CancellationToken cancellationToken = default);
    }
}
