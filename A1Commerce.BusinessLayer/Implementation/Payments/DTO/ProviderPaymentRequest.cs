namespace A1Commerce.BusinessLayer.Implementation.Payments
{
    public sealed record ProviderPaymentRequest(int OrderId, string OrderNumber, decimal Amount, string Currency, string StoreName, string Reference);
}
