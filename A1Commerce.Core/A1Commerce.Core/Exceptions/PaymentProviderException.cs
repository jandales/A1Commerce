namespace A1Commerce.Core.Exceptions
{
    public sealed class PaymentProviderException : AppException
    {
        public PaymentProviderException(string message) : base(message, 502) { }
    }
}
