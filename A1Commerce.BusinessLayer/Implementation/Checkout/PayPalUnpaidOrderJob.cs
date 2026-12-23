using A1Commerce.BusinessLayer.Implementation;
using StoreOrderBusinessLayer = A1Commerce.BusinessLayer.Implementation.Store.OrderBusinessLayer;
using A1Commerce.Core.BackgroundJobs;
using A1Commerce.Core.Enums;
using A1Commerce.Infrastructure;
using A1Commerce.BusinessLayer.Implementation.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A1Commerce.BusinessLayer.Implementation.Checkout
{
    public sealed class PayPalUnpaidOrderJob : IRecurringJob
    {
        private readonly I25DbContext _db;
        private readonly StoreOrderBusinessLayer _orders;
        private readonly IPayPalClient _payPal;
        private readonly PayPalOptions _options;
        private readonly ILogger<PayPalUnpaidOrderJob> _logger;

        public PayPalUnpaidOrderJob(I25DbContext db, StoreOrderBusinessLayer orders, IPayPalClient payPal, IOptions<PayPalOptions> options, ILogger<PayPalUnpaidOrderJob> logger)
        {
            _db = db;
            _orders = orders;
            _payPal = payPal;
            _options = options.Value;
            _logger = logger;
        }

        public string Cron => "*/10 * * * *";

        public async Task ExecuteAsync(CancellationToken cancellationToken)
        {
            var cutoff = DateTime.UtcNow.AddMinutes(-Math.Max(15, _options.UnpaidOrderMinutes));

            var stale = await _db.Orders
                .AsNoTracking()
                .Where(o => o.Channel == OrderChannel.Website
                         && o.Status == OrderStatus.Confirmed
                         && o.OrderDate < cutoff
                         && o.Payment != null
                         && o.Payment.Method == PaymentMethod.PayPal
                         && o.Payment.Status == PaymentStatus.Awaiting)
                .Select(o => new { o.id, o.Number, o.GrossTotal, o.Payment!.Reference })
                .Take(100)
                .ToListAsync(cancellationToken);

            foreach (var order in stale)
            {
                try
                {
                    PayPalOrder? payPalOrder = null;

                    if (order.Reference != null && _payPal.IsConfigured)
                        payPalOrder = await _payPal.GetOrderAsync(order.Reference, cancellationToken);

                    if (payPalOrder?.Capture is { IsCompleted: true, CaptureId: not null } capture && capture.Amount == order.GrossTotal)
                    {
                        await _orders.RecordOnlinePaymentAsync(order.id, capture.CaptureId);
                        _logger.LogInformation("{OrderNumber}: PayPal payment found and recorded.", order.Number);
                    }
                    else if (payPalOrder?.Capture is { Status: "PENDING" })
                    {
                        _logger.LogInformation("{OrderNumber}: PayPal payment still pending review; checking again later.", order.Number);
                    }
                    else if (await _orders.CancelUnpaidAsync(order.id, "PayPal payment was not completed in time."))
                    {
                        await _db.OrderPayments
                            .Where(p => p.OrderId == order.id && p.Status == PaymentStatus.Awaiting)
                            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PaymentStatus.Expired), cancellationToken);
                        _logger.LogInformation("{OrderNumber}: unpaid PayPal order cancelled and restocked.", order.Number);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning(ex, "{OrderNumber}: could not settle the unpaid PayPal order; will retry.", order.Number);
                }
            }
        }
    }
}
