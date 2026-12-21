using A1Commerce.BusinessLayer.Implementation;
using StoreOrderBusinessLayer = A1Commerce.BusinessLayer.Implementation.Store.OrderBusinessLayer;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Core.Exceptions;
using A1Commerce.Infrastructure;
using A1Commerce.BusinessLayer.Implementation.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace A1Commerce.BusinessLayer.Implementation.Checkout
{
    public sealed record CheckoutStarted(int OrderId, string OrderNumber, string PayPalOrderId, decimal Total, string Currency);

    public sealed record CheckoutResult(int OrderId, string OrderNumber, string Status, decimal Total, string Currency);

    public sealed class StoreCheckoutService
    {
        private readonly StoreOrderBusinessLayer _orders;
        private readonly IPayPalClient _payPal;
        private readonly IStoreSettings _settings;
        private readonly I25DbContext _db;
        private readonly ILogger<StoreCheckoutService> _logger;

        public StoreCheckoutService(StoreOrderBusinessLayer orders, IPayPalClient payPal, IStoreSettings settings, I25DbContext db, ILogger<StoreCheckoutService> logger)
        {
            _orders = orders;
            _payPal = payPal;
            _settings = settings;
            _db = db;
            _logger = logger;
        }

        public async Task<CheckoutStarted> StartAsync(CustomerProfile customer, StoreCheckoutRequest request, CancellationToken cancellationToken)
        {
            if (!_payPal.IsConfigured)
                throw new ConflictException("PayPal checkout is not available yet.").WithKey("checkout.paypal_unavailable");

            var settings = await _settings.GetAsync();

            if (string.IsNullOrWhiteSpace(request.Address.Email))
                request.Address.Email = customer.Email;

            var order = await _orders.CreateOrderAsync(new WebsiteOrderRequest
            {
                CustomerId = customer.Id,
                Address = request.Address,
                Lines = request.Lines,
                ShippingMethodId = request.ShippingMethodId,
                CouponCode = request.CouponCode,
                PaymentMethod = PaymentMethod.PayPal
            });

            string payPalOrderId;

            try
            {
                payPalOrderId = await _payPal.CreateOrderAsync(
                    new PayPalOrderInput(order.id, order.Number, order.GrossTotal, settings.CurrencyCode, settings.StoreName),
                    cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "PayPal order could not be created for {OrderNumber}; cancelling it.", order.Number);
                await _orders.CancelUnpaidAsync(order.id, "PayPal checkout could not start.");
                throw new PaymentProviderException("PayPal could not start the payment. Please try again.").WithKey("checkout.paypal_failed");
            }

            await _orders.SetPaymentReferenceAsync(order.id, payPalOrderId);

            return new CheckoutStarted(order.id, order.Number, payPalOrderId, order.GrossTotal, settings.CurrencyCode);
        }

        public async Task<CheckoutResult> PlaceCashOnDeliveryAsync(CustomerProfile customer, StoreCheckoutRequest request)
        {
            var settings = await _settings.GetAsync();

            if (!settings.CashOnDeliveryEnabled)
                throw new ConflictException("Cash on delivery is not available.").WithKey("checkout.cod_unavailable");

            if (string.IsNullOrWhiteSpace(request.Address.Email))
                request.Address.Email = customer.Email;

            var order = await _orders.CreateOrderAsync(new WebsiteOrderRequest
            {
                CustomerId = customer.Id,
                Address = request.Address,
                Lines = request.Lines,
                ShippingMethodId = request.ShippingMethodId,
                CouponCode = request.CouponCode,
                PaymentMethod = PaymentMethod.CashOnDelivery
            });

            return Result(order, "pending", settings.CurrencyCode);
        }

        public async Task<CouponCheckResult> CheckCouponAsync(CustomerProfile customer, StoreCouponRequest request)
        {
            return await _orders.CheckCouponAsync(customer.Id, request.Code, request.Lines);
        }

        public async Task<CheckoutResult> CaptureAsync(int customerId, int orderId, CancellationToken cancellationToken)
        {
            var order = await GetOrderAsync(customerId, orderId);
            var currency = (await _settings.GetAsync()).CurrencyCode;

            if (order.Payment!.Status == PaymentStatus.Paid)
                return Result(order, "paid", currency);

            if (order.Status == OrderStatus.Cancelled || string.IsNullOrEmpty(order.Payment.Reference))
                throw new ConflictException("This order was cancelled. Nothing was charged; please check out again.").WithKey("checkout.order_cancelled");

            PayPalCapture capture;

            try
            {
                capture = await _payPal.CaptureOrderAsync(order.Payment.Reference, cancellationToken);
            }
            catch (PayPalDeclinedException ex)
            {
                _logger.LogInformation("PayPal declined {OrderNumber}: {Message}", order.Number, ex.Message);
                await _orders.CancelUnpaidAsync(order.id, "PayPal declined the payment.");
                throw new ConflictException("PayPal declined the payment. Nothing was charged; please try again or use another card or account.").WithKey("checkout.paypal_declined");
            }

            if (!capture.IsCompleted)
            {
                _logger.LogWarning("PayPal capture for {OrderNumber} is {Status}.", order.Number, capture.Status);
                return Result(order, "processing", currency);
            }

            if (capture.Amount != order.GrossTotal || !string.Equals(capture.Currency, currency, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogError("PayPal captured {Amount} {Currency} for {OrderNumber}, which totals {Total} {StoreCurrency}. Refunding.",
                    capture.Amount, capture.Currency, order.Number, order.GrossTotal, currency);
                await RefundAsync(capture, order.Number, cancellationToken);
                await _orders.CancelUnpaidAsync(order.id, "PayPal captured a different amount; refunded.");
                throw new ConflictException("The payment did not match your order, so it was refunded. Please check out again.").WithKey("checkout.amount_mismatch");
            }

            if (!await _orders.RecordOnlinePaymentAsync(order.id, capture.CaptureId ?? order.Payment.Reference))
            {
                _logger.LogWarning("{OrderNumber} was cancelled before its PayPal payment arrived. Refunding.", order.Number);
                await RefundAsync(capture, order.Number, cancellationToken);
                throw new ConflictException("This order was cancelled before the payment arrived, so the payment was refunded. Please check out again.").WithKey("checkout.cancelled_refunded");
            }

            return Result(order, "paid", currency);
        }

        public async Task CancelAsync(int customerId, int orderId)
        {
            var order = await GetOrderAsync(customerId, orderId);

            if (order.Payment!.Status == PaymentStatus.Awaiting && order.Status == OrderStatus.Confirmed)
                await _orders.CancelUnpaidAsync(order.id, "Shopper left PayPal checkout.");
        }

        private async Task RefundAsync(PayPalCapture capture, string orderNumber, CancellationToken cancellationToken)
        {
            if (capture.CaptureId == null)
                return;

            try
            {
                await _payPal.RefundCaptureAsync(capture.CaptureId, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogCritical(ex, "Refund of PayPal capture {CaptureId} for {OrderNumber} FAILED. Refund it in the PayPal dashboard.", capture.CaptureId, orderNumber);
            }
        }

        private async Task<Order> GetOrderAsync(int customerId, int orderId)
        {
            var order = await _db.Orders
                .AsNoTracking()
                .Include(o => o.Payment)
                .FirstOrDefaultAsync(o => o.id == orderId
                    && o.CustomerId == customerId
                    && o.Channel == OrderChannel.Website
                    && o.Payment != null
                    && o.Payment.Method == PaymentMethod.PayPal);

            if (order == null)
                throw NotFoundException.ForEntity(nameof(Order));

            return order;
        }

        private static CheckoutResult Result(Order order, string status, string currency)
        {
            return new CheckoutResult(order.id, order.Number, status, order.GrossTotal, currency);
        }
    }
}
