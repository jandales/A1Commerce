namespace A1Commerce.BusinessLayer.Implementation.Payments
{
    public sealed record PayPalOrderInput(int OrderId, string OrderNumber, decimal Amount, string Currency, string BrandName);
}
