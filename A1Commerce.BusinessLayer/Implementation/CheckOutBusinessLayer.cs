using A1Commerce.BusinessLayer.Helpers;
using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Checkout;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.Auth;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Core.Exceptions;

namespace A1Commerce.BusinessLayer.Implementation
{
    public class CheckOutBusinessLayer : BaseBusinessLayer<Order>
    {
        private readonly OrderServices _orders;
        private readonly InventoryServices _inventory;
        private readonly IPaymentService _payments;
        private readonly IStoreSettings _settings;

        public CheckOutBusinessLayer(IRepository db, ICurrentUser currentUser, OrderServices orders, InventoryServices inventory, IPaymentService payments, IStoreSettings settings) : base(db, currentUser)
        {
            _orders = orders;
            _inventory = inventory;
            _payments = payments;
            _settings = settings;
        }

        public async Task<CheckoutResult> CheckoutAsync(CheckoutRequest request, CancellationToken cancellationToken)
        {
            if (request.PaymentMethod is not (PaymentMethod.CashOnDelivery or PaymentMethod.PayPal))
                throw BusinessRuleException.ForField(nameof(CheckoutRequest.PaymentMethod), "Choose how you want to pay.");

            await _payments.EnsureAvailableAsync(request.PaymentMethod.Value);

            var settings = await _settings.GetAsync();

            var order = await RetryHelper.RetryOnConflictAsync(_context, async () =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

                // 1. Create order
                var created = await _orders.CreateOrderAsync(new OrderRequest
                {
                    CustomerId = request.CustomerId,
                    Address = request.Address,
                    Lines = request.Lines,
                    ShippingMethodId = request.ShippingMethodId,
                    CouponCode = request.CouponCode,
                    PaymentMethod = request.PaymentMethod,
                    Channel = OrderChannel.Website
                });

                // 2. Update inventory
                await _inventory.DeductStockAsync(created);

                await transaction.CommitAsync(cancellationToken);

                return created;
            });

            var payment = await _payments.CreatePaymentAsync(new PaymentRequest
            {
                OrderId = order.id,
                Amount = order.GrossTotal,
                Currency = settings.CurrencyCode,
                PaymentMethod = request.PaymentMethod.Value
            }, cancellationToken);

            return new CheckoutResult(
                order.id,
                order.Number, "pending", 
                order.GrossTotal,
                settings.CurrencyCode,
                payment
             );
        }
    }
}
