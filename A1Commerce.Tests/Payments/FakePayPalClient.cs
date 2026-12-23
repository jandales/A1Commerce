using System.Net;
using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.BusinessLayer.Implementation.Payments;
using A1Commerce.Core.Exceptions;

namespace A1Commerce.Tests.Payments
{
    public sealed class FakePayPalClient : IPayPalClient
    {
        private readonly Dictionary<string, string> _created = new();
        private readonly Dictionary<string, decimal> _amounts = new();
        private readonly Dictionary<string, PayPalCapture> _captures = new();
        private readonly Dictionary<string, string> _refunds = new();

        public bool IsConfigured { get; set; } = true;
        public string ClientId { get; } = "test-client";
        public bool TimeoutAfterCreate { get; set; }
        public bool TimeoutAfterCapture { get; set; }
        public bool TimeoutAfterRefund { get; set; }
        public bool RefuseCreate { get; set; }
        public string? DeclineWith { get; set; }
        public decimal? CaptureAmount { get; set; }
        public bool SignatureValid { get; set; } = true;
        public List<string> CreateRequestIds { get; } = new();
        public List<decimal> RefundAmounts { get; } = new();

        public async Task<string> CreateOrderAsync(PayPalOrderInput input, CancellationToken cancellationToken = default)
        {
            return (await CreateCheckoutOrderAsync(input, $"a1-order-{input.OrderId}", cancellationToken)).Id;
        }

        public Task<PayPalCreatedOrder> CreateCheckoutOrderAsync(PayPalOrderInput input, string requestId, CancellationToken cancellationToken = default)
        {
            CreateRequestIds.Add(requestId);

            if (RefuseCreate)
                throw new PayPalHttpException(HttpStatusCode.UnprocessableEntity, "CURRENCY_NOT_SUPPORTED");

            if (!_created.TryGetValue(requestId, out var id))
            {
                id = "PP" + Guid.NewGuid().ToString("N")[..12];
                _created[requestId] = id;
                _amounts[id] = input.Amount;
            }

            if (TimeoutAfterCreate)
                throw new TaskCanceledException();

            return Task.FromResult(new PayPalCreatedOrder(id, "https://paypal.test/approve/" + id));
        }

        public Task<PayPalCapture> CaptureOrderAsync(string payPalOrderId, CancellationToken cancellationToken = default)
        {
            if (DeclineWith != null)
                throw new PayPalDeclinedException(DeclineWith);

            var capture = CaptureDirectly(payPalOrderId);

            if (TimeoutAfterCapture)
                throw new TaskCanceledException();

            return Task.FromResult(capture);
        }

        public Task<PayPalOrder?> GetOrderAsync(string payPalOrderId, CancellationToken cancellationToken = default)
        {
            if (!_amounts.ContainsKey(payPalOrderId))
                return Task.FromResult<PayPalOrder?>(null);

            var capture = _captures.GetValueOrDefault(payPalOrderId);
            return Task.FromResult<PayPalOrder?>(new PayPalOrder(capture == null ? "CREATED" : "COMPLETED", capture, "https://paypal.test/approve/" + payPalOrderId));
        }

        public Task RefundCaptureAsync(string captureId, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        public Task<PayPalRefund> RefundAsync(string captureId, decimal amount, string currency, string requestId, string? note, CancellationToken cancellationToken = default)
        {
            if (!_refunds.TryGetValue(requestId, out var id))
            {
                id = "RF" + Guid.NewGuid().ToString("N")[..12];
                _refunds[requestId] = id;
                RefundAmounts.Add(amount);
            }

            if (TimeoutAfterRefund)
                throw new TaskCanceledException();

            return Task.FromResult(new PayPalRefund(id, "COMPLETED"));
        }

        public Task<bool> VerifyWebhookAsync(PayPalWebhookHeaders headers, string body, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(SignatureValid);
        }

        public PayPalCapture CaptureDirectly(string payPalOrderId)
        {
            lock (_captures)
            {
                if (!_captures.TryGetValue(payPalOrderId, out var capture))
                {
                    capture = new PayPalCapture("COMPLETED", "CP" + Guid.NewGuid().ToString("N")[..12], CaptureAmount ?? _amounts[payPalOrderId], "USD");
                    _captures[payPalOrderId] = capture;
                }

                return capture;
            }
        }
    }
}
