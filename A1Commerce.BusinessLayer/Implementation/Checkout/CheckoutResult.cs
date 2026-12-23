namespace A1Commerce.BusinessLayer.Implementation.Checkout
{
    public sealed record CheckoutResult(int OrderId, string OrderNumber, string Status, decimal Total, string Currency);
}
