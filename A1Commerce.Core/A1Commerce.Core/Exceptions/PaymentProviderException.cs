namespace A1Commerce.Core.Exceptions
{
    public sealed class PaymentProviderException : AppException
    {
        public PaymentProviderException(string message, string? code = null) : base(message, 502)
        {
            Code = code;
        }

        public string? Code { get; }
    }
}
