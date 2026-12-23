using A1Commerce.Core.Enums;
using A1Commerce.Core.Exceptions;

namespace A1Commerce.BusinessLayer.Implementation.Payments
{
    public sealed class PayPalPaymentProvider : IPaymentProvider
    {
        private readonly IPayPalClient _client;

        public PayPalPaymentProvider(IPayPalClient client)
        {
            _client = client;
        }

        public PaymentMethod Method
        {
            get { return PaymentMethod.PayPal; }
        }

        public PaymentProviderType Provider
        {
            get { return PaymentProviderType.PayPal; }
        }

        public Task EnsureAvailableAsync()
        {
            if (!_client.IsConfigured)
                throw new ConflictException("PayPal checkout is not available yet.").WithKey("checkout.paypal_unavailable");

            return Task.CompletedTask;
        }

        public async Task<ProviderPayment> CreateAsync(ProviderPaymentRequest request, CancellationToken cancellationToken = default)
        {
            var input = new PayPalOrderInput(request.OrderId, request.OrderNumber, request.Amount, request.Currency, request.StoreName);
            var order = await CallAsync(() => _client.CreateCheckoutOrderAsync(input, request.Reference, cancellationToken), cancellationToken);

            return new ProviderPayment(PaymentStatus.Awaiting, order.Id, order.ApprovalUrl);
        }

        public async Task<ProviderPaymentState> CaptureAsync(string providerPaymentId, CancellationToken cancellationToken = default)
        {
            try
            {
                var capture = await CallAsync(() => _client.CaptureOrderAsync(providerPaymentId, cancellationToken), cancellationToken);
                return FromCapture(capture);
            }
            catch (PayPalDeclinedException ex) when (ex.Issue is "ORDER_NOT_APPROVED" or "PAYER_ACTION_REQUIRED")
            {
                return new ProviderPaymentState(ProviderPaymentOutcome.Open, Code: ex.Issue);
            }
            catch (PayPalDeclinedException ex)
            {
                return new ProviderPaymentState(ProviderPaymentOutcome.Failed, Code: ex.Issue);
            }
        }

        public async Task<ProviderPaymentState> GetStatusAsync(string providerPaymentId, CancellationToken cancellationToken = default)
        {
            var order = await CallAsync(() => _client.GetOrderAsync(providerPaymentId, cancellationToken), cancellationToken);

            if (order == null)
                return new ProviderPaymentState(ProviderPaymentOutcome.NotFound);

            if (order.Capture != null)
                return FromCapture(order.Capture);

            switch (order.Status)
            {
                case "VOIDED":
                    return new ProviderPaymentState(ProviderPaymentOutcome.Failed, Code: order.Status);
                case "COMPLETED":
                    return new ProviderPaymentState(ProviderPaymentOutcome.Processing, Code: order.Status);
                default:
                    return new ProviderPaymentState(ProviderPaymentOutcome.Open, Code: order.Status, PaymentUrl: order.ApprovalUrl);
            }
        }

        public Task CancelAsync(string? providerPaymentId, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        public async Task<ProviderRefund> RefundAsync(ProviderRefundRequest request, CancellationToken cancellationToken = default)
        {
            var refund = await CallAsync(
                () => _client.RefundAsync(request.TransactionId, request.Amount, request.Currency, request.Reference, request.Reason, cancellationToken),
                cancellationToken);

            if (refund.Status is "FAILED" or "CANCELLED")
                throw new PaymentProviderException("PayPal could not refund the payment.", refund.Status);

            return new ProviderRefund(refund.Id, refund.Status == "COMPLETED", refund.Status);
        }

        private static ProviderPaymentState FromCapture(PayPalCapture capture)
        {
            switch (capture.Status)
            {
                case "COMPLETED":
                case "PARTIALLY_REFUNDED":
                case "REFUNDED":
                    return new ProviderPaymentState(ProviderPaymentOutcome.Paid, capture.CaptureId, capture.Amount, capture.Currency, capture.Status);
                case "DECLINED":
                case "FAILED":
                    return new ProviderPaymentState(ProviderPaymentOutcome.Failed, capture.CaptureId, Code: capture.Status);
                default:
                    return new ProviderPaymentState(ProviderPaymentOutcome.Processing, capture.CaptureId, Code: capture.Status);
            }
        }

        private static async Task<T> CallAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
        {
            try
            {
                return await action();
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new PaymentTimeoutException("PayPal did not answer in time.");
            }
            catch (HttpRequestException)
            {
                throw new PaymentTimeoutException("The connection to PayPal was interrupted.");
            }
            catch (PayPalHttpException ex) when ((int)ex.HttpStatus >= 500)
            {
                throw new PaymentTimeoutException("PayPal had a temporary problem.");
            }
            catch (PayPalHttpException ex)
            {
                throw new PaymentProviderException("PayPal refused the request.", ex.Issue);
            }
        }
    }
}
