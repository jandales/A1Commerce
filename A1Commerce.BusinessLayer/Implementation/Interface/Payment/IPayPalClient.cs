using A1Commerce.BusinessLayer.Implementation.Payments;

namespace A1Commerce.BusinessLayer.Implementation
{
    public interface IPayPalClient
    {
        bool IsConfigured { get; }

        string ClientId { get; }

        Task<string> CreateOrderAsync(PayPalOrderInput input, CancellationToken cancellationToken = default);

        Task<PayPalCapture> CaptureOrderAsync(string payPalOrderId, CancellationToken cancellationToken = default);

        Task<PayPalOrder?> GetOrderAsync(string payPalOrderId, CancellationToken cancellationToken = default);

        Task RefundCaptureAsync(string captureId, CancellationToken cancellationToken = default);
    }
}
