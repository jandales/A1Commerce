namespace A1Commerce.BusinessLayer.Implementation.Payments
{
    public sealed record ProviderRefundRequest(string TransactionId, decimal Amount, string Currency, string Reference, string? Reason);
}
