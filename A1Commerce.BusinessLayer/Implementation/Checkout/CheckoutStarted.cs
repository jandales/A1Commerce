namespace A1Commerce.BusinessLayer.Implementation.Checkout
{
    public sealed record CheckoutStarted(int OrderId, string OrderNumber, string PayPalOrderId, decimal Total, string Currency);
}
