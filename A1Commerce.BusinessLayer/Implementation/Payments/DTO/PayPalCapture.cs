namespace A1Commerce.BusinessLayer.Implementation.Payments
{
    public sealed record PayPalCapture(string Status, string? CaptureId, decimal? Amount, string? Currency)
    {
        public bool IsCompleted
        {
            get { return Status == "COMPLETED"; }
        }
    }
}
