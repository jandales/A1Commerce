namespace A1Commerce.Core.Exceptions
{
    public sealed class PaymentTimeoutException : AppException
    {
        public PaymentTimeoutException(string message) : base(message, 504)
        {
            WithKey("payments.unconfirmed");
        }
    }
}
