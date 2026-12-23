namespace A1Commerce.BusinessLayer.Implementation.Payments
{
    public sealed record PayPalOrder(string Status, PayPalCapture? Capture, string? ApprovalUrl = null);
}
