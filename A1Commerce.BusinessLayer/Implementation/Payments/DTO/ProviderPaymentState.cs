namespace A1Commerce.BusinessLayer.Implementation.Payments
{
    public sealed record ProviderPaymentState(
        ProviderPaymentOutcome Outcome,
        string? TransactionId = null,
        decimal? Amount = null,
        string? Currency = null,
        string? Code = null,
        string? PaymentUrl = null);
}
