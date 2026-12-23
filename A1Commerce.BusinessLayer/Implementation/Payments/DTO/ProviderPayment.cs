using A1Commerce.Core.Enums;

namespace A1Commerce.BusinessLayer.Implementation.Payments
{
    public sealed record ProviderPayment(PaymentStatus Status, string? ProviderPaymentId, string? PaymentUrl);
}
