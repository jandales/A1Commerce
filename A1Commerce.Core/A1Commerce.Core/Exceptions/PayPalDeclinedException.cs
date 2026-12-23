namespace A1Commerce.Core.Exceptions
{
    public sealed class PayPalDeclinedException : Exception
    {
        public PayPalDeclinedException(string issue) : base("PayPal declined the payment: " + issue)
        {
            Issue = issue;
        }

        public string Issue { get; }
    }
}
