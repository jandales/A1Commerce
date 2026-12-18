using System.Net;

namespace A1Commerce.Core.Exceptions
{
    public sealed class PayPalHttpException : AppException
    {
        public PayPalHttpException(HttpStatusCode status, string? issue)
            : base($"PayPal returned {(int)status}{(issue == null ? "" : " " + issue)}.", 502)
        {
            HttpStatus = status;
            Issue = issue;
        }

        public HttpStatusCode HttpStatus { get; }

        public string? Issue { get; }
    }
}
