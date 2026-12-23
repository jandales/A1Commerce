using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.BusinessLayer.Implementation.Checkout;
using A1Commerce.BusinessLayer.Implementation.Payments;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Core.Exceptions;
using A1Commerce.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StoreOrderBusinessLayer = A1Commerce.BusinessLayer.Implementation.Store.OrderBusinessLayer;

namespace A1Commerce.Tests.Payments
{
    [Collection(DatabaseCollection.Name)]
    public class PaymentServiceTests
    {
        private readonly DatabaseFixture _db;
        private readonly FakePayPalClient _payPal = new();

        public PaymentServiceTests(DatabaseFixture db)
        {
            _db = db;
        }

        private (PaymentService Payments, CheckOutBusinessLayer Checkout, PayPalWebhookService Webhooks) NewServices()
        {
            var repository = new BaseRepository(_db.CreateContext());
            var user = new TestCurrentUser(null);
            var settings = new TestSettings();
            var orderServices = new OrderServices(repository, user, settings);
            var inventory = new InventoryServices(repository);
            var orders = new StoreOrderBusinessLayer(repository, user, settings, orderServices, inventory);
            var providers = new IPaymentProvider[] { new CodPaymentProvider(settings), new PayPalPaymentProvider(_payPal) };
            var payments = new PaymentService(repository, providers, orders, settings, new KeyTranslator(), NullLogger<PaymentService>.Instance);

            return (payments,
                new CheckOutBusinessLayer(repository, user, orderServices, inventory, payments, settings),
                new PayPalWebhookService(repository, _payPal, payments, NullLogger<PayPalWebhookService>.Instance));
        }

        private async Task<(CheckoutResult Result, int CustomerId, int ProductId)> CheckoutAsync(PaymentMethod method = PaymentMethod.PayPal)
        {
            var product = await _db.CreateProductAsync();
            await using var context = _db.CreateContext();
            await context.Products.Where(p => p.id == product.id).ExecuteUpdateAsync(s => s.SetProperty(p => p.RegularPrice, 100m).SetProperty(p => p.SalePrice, (decimal?)null));
            context.ProductStocks.Add(new ProductStock { ProductId = product.id, QtyAvailable = 10, Cost = 40m });
            var email = $"payer-{Guid.NewGuid():N}@test.local";
            var customer = new Customer { Name = "Payer", Email = email, NormalizedEmail = email.ToUpperInvariant(), PasswordHash = "not-a-real-hash" };
            var shipping = new ShippingMethod { Name = $"Ship {Guid.NewGuid():N}", Fee = 0m, IsActive = true };
            context.AddRange(customer, shipping);
            await context.SaveChangesAsync();

            var result = await NewServices().Checkout.CheckoutAsync(new CheckoutRequest
            {
                CustomerId = customer.id,
                Address = new OrderAddressDto { FirstName = "Ana", LastName = "Reyes", Phone = "0917", Line1 = "1 Main", City = "Lima", Country = "Peru" },
                ShippingMethodId = shipping.id,
                PaymentMethod = method,
                Lines = new List<OrderLineDto> { new() { ProductId = product.id, Quantity = 1 } }
            }, CancellationToken.None);

            return (result, customer.id, product.id);
        }

        private async Task<int> StockAsync(int productId)
        {
            return (await _db.StockOfAsync(productId)).QtyAvailable;
        }

        private static PayPalWebhookHeaders Headers()
        {
            return new PayPalWebhookHeaders("id", "time", "sig", "https://cert", "algo");
        }

        [Fact]
        public async Task Cash_on_delivery_stays_pending()
        {
            var (result, _, productId) = await CheckoutAsync(PaymentMethod.CashOnDelivery);

            Assert.Equal(PaymentStatus.Pending, result.Payment!.Status);
            Assert.Null(result.Payment.PaymentUrl);
            Assert.Empty(_payPal.CreateRequestIds);
            Assert.Equal(9, await StockAsync(productId));
        }

        [Fact]
        public async Task PayPal_checkout_returns_the_approval_url_and_capture_marks_it_paid_once()
        {
            var (result, customerId, _) = await CheckoutAsync();
            Assert.Equal(PaymentStatus.Awaiting, result.Payment!.Status);
            Assert.StartsWith("https://paypal.test/approve/", result.Payment.PaymentUrl);

            var first = await NewServices().Payments.CaptureAsync(result.Payment.PaymentId, customerId);
            var second = await NewServices().Payments.CaptureAsync(result.Payment.PaymentId, customerId);

            Assert.Equal(PaymentStatus.Paid, first.Status);
            Assert.Equal(PaymentStatus.Paid, second.Status);
            var details = await NewServices().Payments.GetAsync(result.Payment.PaymentId, customerId);
            Assert.Single(details.Transactions, t => t.Type == PaymentTransactionType.Capture);
        }

        [Fact]
        public async Task Simultaneous_captures_record_one_payment()
        {
            var (result, customerId, _) = await CheckoutAsync();

            var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => NewServices().Payments.CaptureAsync(result.Payment!.PaymentId, customerId)));

            Assert.All(results, r => Assert.Equal(PaymentStatus.Paid, r.Status));
            Assert.Empty(_payPal.RefundAmounts);
            var details = await NewServices().Payments.GetAsync(result.Payment!.PaymentId, customerId);
            Assert.Single(details.Transactions, t => t.Type == PaymentTransactionType.Capture);
        }

        [Fact]
        public async Task Another_customer_cannot_see_or_use_the_payment()
        {
            var (result, customerId, _) = await CheckoutAsync();
            var id = result.Payment!.PaymentId;

            await Assert.ThrowsAsync<NotFoundException>(() => NewServices().Payments.GetAsync(id, customerId + 1));
            await Assert.ThrowsAsync<NotFoundException>(() => NewServices().Payments.GetByOrderAsync(result.OrderId, customerId + 1));
            await Assert.ThrowsAsync<NotFoundException>(() => NewServices().Payments.CaptureAsync(id, customerId + 1));
            await Assert.ThrowsAsync<NotFoundException>(() => NewServices().Payments.CancelAsync(id, customerId + 1));
            await Assert.ThrowsAsync<NotFoundException>(() => NewServices().Payments.RetryAsync(id, customerId + 1));
        }

        [Fact]
        public async Task A_timeout_while_creating_keeps_the_order_and_retries_the_same_attempt()
        {
            _payPal.TimeoutAfterCreate = true;
            var (result, customerId, productId) = await CheckoutAsync();
            Assert.Equal(PaymentStatus.Processing, result.Payment!.Status);
            Assert.Equal(9, await StockAsync(productId));

            _payPal.TimeoutAfterCreate = false;
            var retried = await NewServices().Payments.RetryAsync(result.Payment.PaymentId, customerId);

            Assert.Equal(PaymentStatus.Awaiting, retried.Status);
            Assert.Equal(2, _payPal.CreateRequestIds.Count);
            Assert.Single(_payPal.CreateRequestIds.Distinct());
        }

        [Fact]
        public async Task A_timeout_while_capturing_is_checked_and_not_treated_as_a_failure()
        {
            var (result, customerId, _) = await CheckoutAsync();
            _payPal.TimeoutAfterCapture = true;

            var captured = await NewServices().Payments.CaptureAsync(result.Payment!.PaymentId, customerId);

            Assert.Equal(PaymentStatus.Paid, captured.Status);
        }

        [Fact]
        public async Task A_refused_payment_can_be_retried_with_a_new_attempt()
        {
            _payPal.RefuseCreate = true;
            var (result, customerId, _) = await CheckoutAsync();
            Assert.Equal(PaymentStatus.Failed, result.Payment!.Status);

            _payPal.RefuseCreate = false;
            var retried = await NewServices().Payments.RetryAsync(result.Payment.PaymentId, customerId);

            Assert.Equal(PaymentStatus.Awaiting, retried.Status);
            Assert.Equal(2, _payPal.CreateRequestIds.Distinct().Count());
        }

        [Fact]
        public async Task A_declined_payment_keeps_the_order_and_can_be_retried()
        {
            var (result, customerId, productId) = await CheckoutAsync();
            var id = result.Payment!.PaymentId;
            _payPal.DeclineWith = "INSTRUMENT_DECLINED";
            Assert.Equal(PaymentStatus.Failed, (await NewServices().Payments.CaptureAsync(id, customerId)).Status);
            Assert.Equal(9, await StockAsync(productId));

            _payPal.DeclineWith = null;
            var retried = await NewServices().Payments.RetryAsync(id, customerId);

            Assert.NotEqual(result.Payment.ProviderPaymentId, retried.ProviderPaymentId);
            Assert.Equal(PaymentStatus.Paid, (await NewServices().Payments.CaptureAsync(id, customerId)).Status);
        }

        [Fact]
        public async Task An_unapproved_payment_is_not_captured()
        {
            var (result, customerId, _) = await CheckoutAsync();
            _payPal.DeclineWith = "ORDER_NOT_APPROVED";

            await Assert.ThrowsAsync<ConflictException>(() => NewServices().Payments.CaptureAsync(result.Payment!.PaymentId, customerId));
        }

        [Fact]
        public async Task Cancelling_restocks_and_money_arriving_later_is_returned()
        {
            var (result, customerId, productId) = await CheckoutAsync();
            var cancelled = await NewServices().Payments.CancelAsync(result.Payment!.PaymentId, customerId);
            Assert.Equal(PaymentStatus.Cancelled, cancelled.Status);
            Assert.Equal(10, await StockAsync(productId));

            _payPal.CaptureDirectly(result.Payment.ProviderPaymentId!);
            await Assert.ThrowsAsync<ConflictException>(() => NewServices().Payments.SyncAsync(PaymentProviderType.PayPal, result.Payment.ProviderPaymentId!, false));

            Assert.Equal(new[] { 100m }, _payPal.RefundAmounts);
        }

        [Fact]
        public async Task A_different_captured_amount_is_refunded_and_the_order_cancelled()
        {
            _payPal.CaptureAmount = 1m;
            var (result, customerId, productId) = await CheckoutAsync();

            await Assert.ThrowsAsync<ConflictException>(() => NewServices().Payments.CaptureAsync(result.Payment!.PaymentId, customerId));

            Assert.Equal(new[] { 1m }, _payPal.RefundAmounts);
            Assert.Equal(10, await StockAsync(productId));
            Assert.Equal(PaymentStatus.Cancelled, (await NewServices().Payments.GetAsync(result.Payment!.PaymentId, customerId)).Status);
        }

        [Fact]
        public async Task Refunds_can_be_partial_and_never_exceed_the_payment()
        {
            var (result, customerId, _) = await CheckoutAsync();
            var id = result.Payment!.PaymentId;
            await Assert.ThrowsAsync<ConflictException>(() => NewServices().Payments.RefundAsync(id, new RefundPaymentRequest()));
            await NewServices().Payments.CaptureAsync(id, customerId);

            Assert.Equal(PaymentStatus.PartiallyRefunded, (await NewServices().Payments.RefundAsync(id, new RefundPaymentRequest { Amount = 30m })).Status);
            await Assert.ThrowsAsync<BusinessRuleException>(() => NewServices().Payments.RefundAsync(id, new RefundPaymentRequest { Amount = 80m }));
            await Assert.ThrowsAsync<BusinessRuleException>(() => NewServices().Payments.RefundAsync(id, new RefundPaymentRequest { Amount = -1m }));

            var full = await NewServices().Payments.RefundAsync(id, new RefundPaymentRequest());

            Assert.Equal(PaymentStatus.Refunded, full.Status);
            Assert.Equal(100m, full.RefundedAmount);
            Assert.Equal(new[] { 30m, 70m }, _payPal.RefundAmounts);
        }

        [Fact]
        public async Task A_refund_that_timed_out_is_repeated_without_paying_twice()
        {
            var (result, customerId, _) = await CheckoutAsync();
            var id = result.Payment!.PaymentId;
            await NewServices().Payments.CaptureAsync(id, customerId);
            _payPal.TimeoutAfterRefund = true;
            await Assert.ThrowsAsync<PaymentTimeoutException>(() => NewServices().Payments.RefundAsync(id, new RefundPaymentRequest { Amount = 40m }));

            _payPal.TimeoutAfterRefund = false;
            var refunded = await NewServices().Payments.RefundAsync(id, new RefundPaymentRequest { Amount = 40m });

            Assert.Equal(40m, refunded.RefundedAmount);
            Assert.Equal(new[] { 40m }, _payPal.RefundAmounts);
        }

        [Fact]
        public async Task An_approval_webhook_captures_the_payment_and_repeats_do_nothing()
        {
            var (result, customerId, _) = await CheckoutAsync();
            var eventId = "WH-" + Guid.NewGuid().ToString("N");
            var body = $$$"""{"id":"{{{eventId}}}","event_type":"CHECKOUT.ORDER.APPROVED","resource":{"id":"{{{result.Payment!.ProviderPaymentId}}}"}}""";

            await NewServices().Webhooks.ProcessAsync(Headers(), body);
            await NewServices().Webhooks.ProcessAsync(Headers(), body);

            var details = await NewServices().Payments.GetAsync(result.Payment.PaymentId, customerId);
            Assert.Equal(PaymentStatus.Paid, details.Status);
            Assert.Single(details.Transactions, t => t.Type == PaymentTransactionType.Capture);
            await using var context = _db.CreateContext();
            Assert.Equal(WebhookProcessingStatus.Processed, (await context.PaymentWebhooks.SingleAsync(w => w.ProviderEventId == eventId)).ProcessingStatus);
        }

        [Fact]
        public async Task A_refund_made_in_PayPal_is_recorded_from_its_webhook()
        {
            var (result, customerId, _) = await CheckoutAsync();
            var paid = await NewServices().Payments.CaptureAsync(result.Payment!.PaymentId, customerId);
            var captureId = (await NewServices().Payments.GetAsync(paid.PaymentId, customerId)).ProviderPaymentId;
            var body = $$$"""{"id":"WH-{{{Guid.NewGuid():N}}}","event_type":"PAYMENT.CAPTURE.REFUNDED","resource":{"id":"RX{{{Guid.NewGuid():N}}}","amount":{"value":"25.00","currency_code":"USD"},"links":[{"rel":"up","href":"https://api.paypal.test/v2/payments/captures/{{{captureId}}}"}]}}""";

            await NewServices().Webhooks.ProcessAsync(Headers(), body);

            var details = await NewServices().Payments.GetAsync(paid.PaymentId, customerId);
            Assert.Equal(PaymentStatus.PartiallyRefunded, details.Status);
            Assert.Equal(25m, details.RefundedAmount);
        }

        [Fact]
        public async Task A_webhook_with_a_bad_signature_is_refused_and_not_stored()
        {
            _payPal.SignatureValid = false;
            var eventId = "WH-" + Guid.NewGuid().ToString("N");

            await Assert.ThrowsAsync<UnauthorizedException>(() => NewServices().Webhooks.ProcessAsync(Headers(), $$"""{"id":"{{eventId}}","event_type":"X"}"""));

            await using var context = _db.CreateContext();
            Assert.False(await context.PaymentWebhooks.AnyAsync(w => w.ProviderEventId == eventId));
        }
    }
}
