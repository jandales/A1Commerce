using A1Commerce.BusinessLayer.Implementation.Payments;

namespace A1Commerce.BusinessLayer.Implementation
{
    public interface IPayPalWebhookService
    {
        Task ProcessAsync(PayPalWebhookHeaders headers, string body, CancellationToken cancellationToken = default);
    }
}
