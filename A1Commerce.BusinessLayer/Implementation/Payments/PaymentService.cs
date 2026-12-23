using System.Linq.Expressions;
using A1Commerce.BusinessLayer.Helpers;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Core.Exceptions;
using A1Commerce.Core.Localization;
using A1Commerce.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StoreOrderBusinessLayer = A1Commerce.BusinessLayer.Implementation.Store.OrderBusinessLayer;

namespace A1Commerce.BusinessLayer.Implementation.Payments
{
    public sealed class PaymentService : IPaymentService
    {
        private readonly I25DbContext _context;
        private readonly IReadOnlyList<IPaymentProvider> _providers;
        private readonly StoreOrderBusinessLayer _orders;
        private readonly IStoreSettings _settings;
        private readonly ITranslator _translator;
        private readonly ILogger<PaymentService> _logger;

        public PaymentService(IRepository db, IEnumerable<IPaymentProvider> providers, StoreOrderBusinessLayer orders, IStoreSettings settings, ITranslator translator, ILogger<PaymentService> logger)
        {
            _context = db.Context;
            _providers = providers.ToList();
            _orders = orders;
            _settings = settings;
            _translator = translator;
            _logger = logger;
        }

        public async Task EnsureAvailableAsync(PaymentMethod method)
        {
            await FindProvider(method).EnsureAvailableAsync();
        }

        public async Task<PaymentResult> CreatePaymentAsync(PaymentRequest request, CancellationToken cancellationToken = default)
        {
            var payment = await LoadAsync(p => p.OrderId == request.OrderId, null, cancellationToken);
            var currency = (await _settings.GetAsync()).CurrencyCode;

            if (request.PaymentMethod != payment.Method)
                throw BusinessRuleException.ForField(nameof(PaymentRequest.PaymentMethod), "The payment method does not match the order.");

            if (request.Amount != payment.Amount)
                throw BusinessRuleException.ForField(nameof(PaymentRequest.Amount), "The amount does not match the order.");

            if (!string.Equals(request.Currency, currency, StringComparison.OrdinalIgnoreCase))
                throw BusinessRuleException.ForField(nameof(PaymentRequest.Currency), "The currency does not match the store.");

            return await ProcessPaymentAsync(payment, cancellationToken);
        }

        public async Task<PaymentDetailsDto> GetAsync(int id, int? customerId, CancellationToken cancellationToken = default)
        {
            var payment = await LoadAsync(p => p.id == id, customerId, cancellationToken);
            return await DetailsAsync(payment, cancellationToken);
        }

        public async Task<List<PaymentDetailsDto>> GetByOrderAsync(int orderId, int? customerId, CancellationToken cancellationToken = default)
        {
            var payment = await LoadAsync(p => p.OrderId == orderId, customerId, cancellationToken);
            return new List<PaymentDetailsDto> { await DetailsAsync(payment, cancellationToken) };
        }

        public async Task<PaymentResult> RetryAsync(int id, int? customerId, CancellationToken cancellationToken = default)
        {
            var payment = await LoadAsync(p => p.id == id, customerId, cancellationToken);
            return await ProcessPaymentAsync(payment, cancellationToken);
        }

        public async Task<PaymentResult> CaptureAsync(int id, int? customerId, CancellationToken cancellationToken = default)
        {
            var payment = await LoadAsync(p => p.id == id, customerId, cancellationToken);
            var provider = FindProvider(payment.Method);

            if (IsSettled(payment.Status))
                return Result(payment, provider, payment.Status, "checkout.paid");

            EnsureOrderOpen(payment);

            if (payment.Reference == null)
                throw new ConflictException("This payment has not been started.").WithKey("payments.not_started");

            return await CaptureAsync(payment, provider, cancellationToken);
        }

        public async Task<PaymentResult> CancelAsync(int id, int? customerId, CancellationToken cancellationToken = default)
        {
            var payment = await LoadAsync(p => p.id == id, customerId, cancellationToken);
            var provider = FindProvider(payment.Method);

            if (IsSettled(payment.Status))
                throw AlreadyPaid();

            if (payment.Order!.Status == OrderStatus.Cancelled)
                return Result(payment, provider, PaymentStatus.Cancelled, "checkout.cancelled");

            await provider.CancelAsync(payment.Reference, cancellationToken);

            if (payment.Reference != null)
            {
                var state = await provider.GetStatusAsync(payment.Reference, cancellationToken);

                if (state.Outcome == ProviderPaymentOutcome.Paid)
                {
                    await CompleteAsync(payment, provider, state, cancellationToken);
                    throw AlreadyPaid();
                }

                if (state.Outcome == ProviderPaymentOutcome.Processing)
                    throw new ConflictException("The payment is still being processed.").WithKey("checkout.processing");
            }

            if (!await _orders.CancelUnpaidAsync(payment.OrderId, "Shopper cancelled the payment."))
                throw new ConflictException("This payment can no longer be cancelled.").WithKey("payments.not_cancellable");

            await CloseAsync(payment, provider, PaymentStatus.Cancelled, cancellationToken);
            return Result(payment, provider, PaymentStatus.Cancelled, "checkout.cancelled");
        }

        public async Task<PaymentDetailsDto> RefundAsync(int id, RefundPaymentRequest request, CancellationToken cancellationToken = default)
        {
            var payment = await LoadAsync(p => p.id == id, null, cancellationToken);
            var provider = FindProvider(payment.Method);

            if (provider.Provider == PaymentProviderType.None)
                throw NotSupported();

            var refund = await ReserveRefundAsync(payment, provider, request.Amount, cancellationToken);

            try
            {
                var result = await provider.RefundAsync(
                    new ProviderRefundRequest(payment.Reference!, refund.Amount, refund.Currency, refund.TransactionReference, TextHelper.Clean(request.Reason)),
                    cancellationToken);

                refund.ProviderTransactionId = result.RefundId;
                refund.ResponseCode = result.Code;
                refund.Status = result.IsCompleted ? PaymentTransactionStatus.Succeeded : PaymentTransactionStatus.Pending;
            }
            catch (PaymentTimeoutException)
            {
                refund.Status = PaymentTransactionStatus.Unknown;
                await SaveTransactionAsync(refund);
                throw;
            }
            catch (PaymentProviderException ex)
            {
                refund.Status = PaymentTransactionStatus.Failed;
                refund.ResponseCode = ex.Code;
                await SaveTransactionAsync(refund);
                throw;
            }

            await SaveTransactionAsync(refund);
            await UpdateRefundStatusAsync(payment);

            return await GetAsync(id, null, cancellationToken);
        }

        public async Task<bool> SyncAsync(PaymentProviderType providerType, string providerPaymentId, bool capture, CancellationToken cancellationToken = default)
        {
            var paymentId = await _context.PaymentTransactions
                .Where(t => t.Provider == providerType && t.Type == PaymentTransactionType.Create && t.ProviderTransactionId == providerPaymentId)
                .Select(t => (int?)t.OrderPaymentId)
                .FirstOrDefaultAsync(cancellationToken);

            if (paymentId == null)
                return false;

            var payment = await LoadAsync(p => p.id == paymentId, null, cancellationToken);

            if (IsSettled(payment.Status))
                return true;

            var provider = FindProvider(payment.Method);

            if (capture && payment.Reference == providerPaymentId && payment.Order!.Status != OrderStatus.Cancelled)
            {
                await CaptureAsync(payment, provider, cancellationToken);
                return true;
            }

            var state = await provider.GetStatusAsync(providerPaymentId, cancellationToken);

            if (state.Outcome == ProviderPaymentOutcome.Paid)
                await CompleteAsync(payment, provider, state, cancellationToken);
            else if (state.Outcome == ProviderPaymentOutcome.Failed && payment.Reference == providerPaymentId)
                await RecordFailureAsync(payment, provider, state.Code, cancellationToken);

            return true;
        }

        public async Task<bool> RecordRefundAsync(PaymentProviderType providerType, string captureId, string refundId, string? reference, decimal amount, CancellationToken cancellationToken = default)
        {
            var payment = await _context.OrderPayments
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Reference == captureId, cancellationToken);

            if (payment == null || !IsSettled(payment.Status) || FindProvider(payment.Method).Provider != providerType)
                return false;

            var refund = await _context.PaymentTransactions.FirstOrDefaultAsync(
                t => t.OrderPaymentId == payment.id
                    && t.Type == PaymentTransactionType.Refund
                    && (t.ProviderTransactionId == refundId || (reference != null && t.TransactionReference == reference)),
                cancellationToken);

            if (refund == null)
            {
                refund = NewTransaction(payment, providerType, PaymentTransactionType.Refund, "ext-" + refundId, amount, await CurrencyAsync(payment, cancellationToken));
                _context.PaymentTransactions.Add(refund);
            }

            refund.ProviderTransactionId = refundId;
            refund.Status = PaymentTransactionStatus.Succeeded;
            refund.ResponseCode = "COMPLETED";

            await _context.SaveChangesAsync(cancellationToken);
            await UpdateRefundStatusAsync(payment);
            return true;
        }

        private async Task<PaymentResult> ProcessPaymentAsync(OrderPayment payment, CancellationToken cancellationToken)
        {
            if (IsSettled(payment.Status))
                throw AlreadyPaid();

            EnsureOrderOpen(payment);

            var provider = FindProvider(payment.Method);
            await provider.EnsureAvailableAsync();

            var attempts = await _context.PaymentTransactions
                .Where(t => t.OrderPaymentId == payment.id && t.Type == PaymentTransactionType.Create)
                .OrderBy(t => t.id)
                .ToListAsync(cancellationToken);
            var last = attempts.LastOrDefault();

            if (last?.Status == PaymentTransactionStatus.Succeeded)
            {
                var existing = await ReuseAsync(payment, provider, cancellationToken);

                if (existing != null)
                    return existing;
            }

            var attempt = last;

            if (attempt == null || attempt.Status is PaymentTransactionStatus.Succeeded or PaymentTransactionStatus.Failed)
            {
                var settings = await _settings.GetAsync();
                attempt = NewTransaction(payment, provider.Provider, PaymentTransactionType.Create, Reference("pay", payment, attempts.Count + 1), payment.Amount, settings.CurrencyCode);
                _context.PaymentTransactions.Add(attempt);
                await _context.SaveChangesAsync(cancellationToken);
            }

            return await SendAttemptAsync(payment, provider, attempt, cancellationToken);
        }

        private async Task<PaymentResult?> ReuseAsync(OrderPayment payment, IPaymentProvider provider, CancellationToken cancellationToken)
        {
            if (payment.Reference == null)
                return Result(payment, provider, payment.Status, "checkout.cod_placed");

            var state = await provider.GetStatusAsync(payment.Reference, cancellationToken);

            switch (state.Outcome)
            {
                case ProviderPaymentOutcome.Paid:
                    return await CompleteAsync(payment, provider, state, cancellationToken);
                case ProviderPaymentOutcome.Processing:
                    return Result(payment, provider, PaymentStatus.Processing, "checkout.processing");
                case ProviderPaymentOutcome.Open:
                    var declined = await _context.PaymentTransactions.AnyAsync(
                        t => t.TransactionReference == FailureReference(payment.Reference), cancellationToken);
                    return declined ? null : Result(payment, provider, payment.Status, "checkout.started", state.PaymentUrl);
                default:
                    return null;
            }
        }

        private async Task<PaymentResult> SendAttemptAsync(OrderPayment payment, IPaymentProvider provider, PaymentTransaction attempt, CancellationToken cancellationToken)
        {
            ProviderPayment created;

            try
            {
                var storeName = (await _settings.GetAsync()).StoreName;
                created = await provider.CreateAsync(
                    new ProviderPaymentRequest(payment.OrderId, payment.Order!.Number, attempt.Amount, attempt.Currency, storeName, attempt.TransactionReference),
                    cancellationToken);
            }
            catch (PaymentTimeoutException ex)
            {
                _logger.LogWarning(ex, "Payment {PaymentId}: the provider did not confirm attempt {Reference}.", payment.id, attempt.TransactionReference);
                attempt.Status = PaymentTransactionStatus.Unknown;
                await SaveTransactionAsync(attempt);
                return Result(payment, provider, PaymentStatus.Processing, "payments.unconfirmed");
            }
            catch (PaymentProviderException ex)
            {
                _logger.LogError(ex, "Payment {PaymentId}: attempt {Reference} was refused ({Code}).", payment.id, attempt.TransactionReference, ex.Code);
                attempt.Status = PaymentTransactionStatus.Failed;
                attempt.ResponseCode = ex.Code;
                await SaveTransactionAsync(attempt);
                return Result(payment, provider, PaymentStatus.Failed, "checkout.paypal_failed");
            }

            attempt.Status = PaymentTransactionStatus.Succeeded;
            attempt.ProviderTransactionId = created.ProviderPaymentId;
            await SaveTransactionAsync(attempt);

            if (created.ProviderPaymentId == null)
                return Result(payment, provider, created.Status, "checkout.cod_placed");

            var updated = await _context.OrderPayments
                .Where(p => p.id == payment.id && p.Status == PaymentStatus.Awaiting && p.Order!.Status != OrderStatus.Cancelled)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Reference, created.ProviderPaymentId)
                    .SetProperty(p => p.intConcurrencyId, p => (int?)((p.intConcurrencyId ?? 0) + 1)));

            if (updated == 0)
                throw OrderCancelled();

            payment.Reference = created.ProviderPaymentId;
            return Result(payment, provider, created.Status, "checkout.started", created.PaymentUrl);
        }

        private async Task<PaymentResult> CaptureAsync(OrderPayment payment, IPaymentProvider provider, CancellationToken cancellationToken)
        {
            ProviderPaymentState state;

            try
            {
                state = await provider.CaptureAsync(payment.Reference!, cancellationToken);
            }
            catch (PaymentTimeoutException ex)
            {
                _logger.LogWarning(ex, "Payment {PaymentId}: the capture was not confirmed; checking its status.", payment.id);
                state = await CheckAfterTimeoutAsync(provider, payment.Reference!, cancellationToken);
            }

            switch (state.Outcome)
            {
                case ProviderPaymentOutcome.Paid:
                    return await CompleteAsync(payment, provider, state, cancellationToken);
                case ProviderPaymentOutcome.Processing:
                    return Result(payment, provider, PaymentStatus.Processing, "checkout.processing");
                case ProviderPaymentOutcome.Failed:
                    await RecordFailureAsync(payment, provider, state.Code, cancellationToken);
                    return Result(payment, provider, PaymentStatus.Failed, "checkout.paypal_declined");
                default:
                    throw new ConflictException("The payment has not been approved yet.").WithKey("payments.not_approved");
            }
        }

        private static async Task<ProviderPaymentState> CheckAfterTimeoutAsync(IPaymentProvider provider, string providerPaymentId, CancellationToken cancellationToken)
        {
            try
            {
                var state = await provider.GetStatusAsync(providerPaymentId, cancellationToken);
                return state.Outcome == ProviderPaymentOutcome.Open ? new ProviderPaymentState(ProviderPaymentOutcome.Processing) : state;
            }
            catch (PaymentTimeoutException)
            {
                return new ProviderPaymentState(ProviderPaymentOutcome.Processing);
            }
        }

        private async Task<PaymentResult> CompleteAsync(OrderPayment payment, IPaymentProvider provider, ProviderPaymentState state, CancellationToken cancellationToken)
        {
            var currency = await CurrencyAsync(payment, cancellationToken);

            if (state.TransactionId == null)
                return Result(payment, provider, PaymentStatus.Processing, "checkout.processing");

            if (state.Amount != payment.Amount || !string.Equals(state.Currency, currency, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogError("Payment {PaymentId}: captured {Amount} {Currency} instead of {Expected} {ExpectedCurrency}. Refunding.",
                    payment.id, state.Amount, state.Currency, payment.Amount, currency);
                await ReturnMoneyAsync(payment, provider, state, currency, cancellationToken);

                if (await _orders.CancelUnpaidAsync(payment.OrderId, "A different amount was captured; refunded."))
                    await CloseAsync(payment, provider, PaymentStatus.Cancelled, cancellationToken);

                throw new ConflictException("The payment did not match the order, so it was refunded.").WithKey("checkout.amount_mismatch");
            }

            if (await MarkPaidAsync(payment, provider, state, currency, cancellationToken))
                return Result(payment, provider, PaymentStatus.Paid, "checkout.paid");

            var current = await LoadAsync(p => p.id == payment.id, null, cancellationToken);

            if (IsSettled(current.Status) && current.Reference == state.TransactionId)
                return Result(current, provider, current.Status, "checkout.paid");

            _logger.LogWarning("Payment {PaymentId}: money arrived for an order that is cancelled or already paid. Refunding.", payment.id);
            await ReturnMoneyAsync(payment, provider, state, currency, cancellationToken);
            throw new ConflictException("This order was closed before the payment arrived, so the payment was refunded.").WithKey("checkout.cancelled_refunded");
        }

        private async Task<bool> MarkPaidAsync(OrderPayment payment, IPaymentProvider provider, ProviderPaymentState state, string currency, CancellationToken cancellationToken)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

            var now = DateTime.UtcNow;
            var claimed = await _context.OrderPayments
                .Where(p => p.id == payment.id && p.Status == PaymentStatus.Awaiting && p.Order!.Status != OrderStatus.Cancelled)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Status, PaymentStatus.Paid)
                    .SetProperty(p => p.Reference, state.TransactionId)
                    .SetProperty(p => p.PaidAt, (DateTime?)now)
                    .SetProperty(p => p.intConcurrencyId, p => (int?)((p.intConcurrencyId ?? 0) + 1)), cancellationToken);

            if (claimed == 0)
                return false;

            var capture = NewTransaction(payment, provider.Provider, PaymentTransactionType.Capture, "capture-" + state.TransactionId, payment.Amount, currency);
            capture.ProviderTransactionId = state.TransactionId;
            capture.Status = PaymentTransactionStatus.Succeeded;
            capture.ResponseCode = state.Code;
            _context.PaymentTransactions.Add(capture);

            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }

        private async Task RecordFailureAsync(OrderPayment payment, IPaymentProvider provider, string? code, CancellationToken cancellationToken)
        {
            var reference = FailureReference(payment.Reference!);

            if (await _context.PaymentTransactions.AnyAsync(t => t.TransactionReference == reference, cancellationToken))
                return;

            var failure = NewTransaction(payment, provider.Provider, PaymentTransactionType.Capture, reference, payment.Amount, await CurrencyAsync(payment, cancellationToken));
            failure.ProviderTransactionId = payment.Reference;
            failure.Status = PaymentTransactionStatus.Failed;
            failure.ResponseCode = code;
            await AddOnceAsync(failure);
        }

        private async Task ReturnMoneyAsync(OrderPayment payment, IPaymentProvider provider, ProviderPaymentState state, string currency, CancellationToken cancellationToken)
        {
            var reference = "return-" + state.TransactionId;
            var refund = await _context.PaymentTransactions.FirstOrDefaultAsync(t => t.TransactionReference == reference, cancellationToken);

            if (refund?.Status == PaymentTransactionStatus.Succeeded)
                return;

            if (refund == null)
            {
                refund = NewTransaction(payment, provider.Provider, PaymentTransactionType.Refund, reference, state.Amount ?? payment.Amount, state.Currency ?? currency);

                if (!await AddOnceAsync(refund))
                    return;
            }

            try
            {
                var result = await provider.RefundAsync(new ProviderRefundRequest(state.TransactionId!, refund.Amount, refund.Currency, reference, null), CancellationToken.None);
                refund.ProviderTransactionId = result.RefundId;
                refund.ResponseCode = result.Code;
                refund.Status = PaymentTransactionStatus.Succeeded;
            }
            catch (Exception ex) when (ex is PaymentTimeoutException or PaymentProviderException)
            {
                _logger.LogCritical(ex, "Payment {PaymentId}: refund of capture {CaptureId} FAILED. Refund it with the provider.", payment.id, state.TransactionId);
                refund.Status = ex is PaymentTimeoutException ? PaymentTransactionStatus.Unknown : PaymentTransactionStatus.Failed;
            }

            await SaveTransactionAsync(refund);
        }

        private async Task<PaymentTransaction> ReserveRefundAsync(OrderPayment payment, IPaymentProvider provider, decimal? amount, CancellationToken cancellationToken)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

            var locked = await _context.OrderPayments
                .Where(p => p.id == payment.id && (p.Status == PaymentStatus.Paid || p.Status == PaymentStatus.PartiallyRefunded) && p.Reference != null)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.intConcurrencyId, p => (int?)((p.intConcurrencyId ?? 0) + 1)), cancellationToken);

            if (locked == 0)
                throw new ConflictException("Only a paid payment can be refunded.").WithKey("payments.not_refundable");

            var refunds = await _context.PaymentTransactions
                .Where(t => t.OrderPaymentId == payment.id && t.Type == PaymentTransactionType.Refund)
                .ToListAsync(cancellationToken);
            var unresolved = refunds.FirstOrDefault(t => t.Status == PaymentTransactionStatus.Unknown
                || (t.Status == PaymentTransactionStatus.Pending && t.ProviderTransactionId == null));

            if (unresolved != null)
            {
                if (amount != null && amount != unresolved.Amount)
                    throw new ConflictException("An earlier refund is not confirmed yet. Repeat it with the same amount first.").WithKey("payments.refund_unresolved", new { amount = unresolved.Amount });

                await transaction.CommitAsync(cancellationToken);
                return unresolved;
            }

            var remaining = payment.Amount - refunds.Where(t => t.Status != PaymentTransactionStatus.Failed).Sum(t => t.Amount);
            var value = amount ?? remaining;

            if (value <= 0 || value > remaining || decimal.Round(value, 2) != value)
                throw BusinessRuleException.ForField(nameof(RefundPaymentRequest.Amount), _translator.Get("payments.refund_amount", new { amount = remaining }));

            var refund = NewTransaction(payment, provider.Provider, PaymentTransactionType.Refund, Reference("refund", payment, refunds.Count + 1), value, await CurrencyAsync(payment, cancellationToken));
            _context.PaymentTransactions.Add(refund);
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return refund;
        }

        private async Task UpdateRefundStatusAsync(OrderPayment payment)
        {
            var refunded = await RefundedAsync(payment.id);

            if (refunded <= 0)
                return;

            var status = refunded >= payment.Amount ? PaymentStatus.Refunded : PaymentStatus.PartiallyRefunded;

            await _context.OrderPayments
                .Where(p => p.id == payment.id && (p.Status == PaymentStatus.Paid || p.Status == PaymentStatus.PartiallyRefunded))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Status, status)
                    .SetProperty(p => p.intConcurrencyId, p => (int?)((p.intConcurrencyId ?? 0) + 1)));
        }

        private async Task<decimal> RefundedAsync(int paymentId)
        {
            return await _context.PaymentTransactions
                .Where(t => t.OrderPaymentId == paymentId
                    && t.Type == PaymentTransactionType.Refund
                    && (t.Status == PaymentTransactionStatus.Succeeded || (t.Status == PaymentTransactionStatus.Pending && t.ProviderTransactionId != null)))
                .SumAsync(t => t.Amount);
        }

        private async Task CloseAsync(OrderPayment payment, IPaymentProvider provider, PaymentStatus status, CancellationToken cancellationToken)
        {
            await _context.OrderPayments
                .Where(p => p.id == payment.id && p.Status == PaymentStatus.Awaiting)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Status, status)
                    .SetProperty(p => p.intConcurrencyId, p => (int?)((p.intConcurrencyId ?? 0) + 1)), cancellationToken);

            var cancel = NewTransaction(payment, provider.Provider, PaymentTransactionType.Cancel, "cancel-" + Reference("pay", payment, 1), payment.Amount, await CurrencyAsync(payment, cancellationToken));
            cancel.ProviderTransactionId = payment.Reference;
            cancel.Status = PaymentTransactionStatus.Succeeded;
            await AddOnceAsync(cancel);
        }

        private async Task<OrderPayment> LoadAsync(Expression<Func<OrderPayment, bool>> match, int? customerId, CancellationToken cancellationToken)
        {
            var payment = await _context.OrderPayments
                .AsNoTracking()
                .Include(p => p.Order)
                .Where(match)
                .Where(p => customerId == null || p.Order!.CustomerId == customerId)
                .FirstOrDefaultAsync(cancellationToken);

            return payment ?? throw NotFoundException.ForEntity("Payment");
        }

        private async Task<PaymentDetailsDto> DetailsAsync(OrderPayment payment, CancellationToken cancellationToken)
        {
            var transactions = await _context.PaymentTransactions
                .AsNoTracking()
                .Where(t => t.OrderPaymentId == payment.id)
                .OrderBy(t => t.id)
                .Select(t => new PaymentTransactionDto
                {
                    Id = t.id,
                    Type = t.Type,
                    Status = t.Status,
                    TransactionReference = t.TransactionReference,
                    ProviderTransactionId = t.ProviderTransactionId,
                    Amount = t.Amount,
                    Currency = t.Currency,
                    ResponseCode = t.ResponseCode,
                    CreatedAt = t.CreateAt
                })
                .ToListAsync(cancellationToken);

            return new PaymentDetailsDto
            {
                Id = payment.id,
                OrderId = payment.OrderId,
                PaymentMethod = payment.Method,
                Provider = _providers.FirstOrDefault(p => p.Method == payment.Method)?.Provider ?? PaymentProviderType.None,
                Status = payment.Status,
                Amount = payment.Amount,
                RefundedAmount = await RefundedAsync(payment.id),
                Currency = await CurrencyAsync(payment, cancellationToken),
                ProviderPaymentId = payment.Reference,
                PaidAt = payment.PaidAt,
                CreatedAt = payment.CreateAt,
                Transactions = transactions
            };
        }

        private async Task<string> CurrencyAsync(OrderPayment payment, CancellationToken cancellationToken)
        {
            var currency = await _context.PaymentTransactions
                .Where(t => t.OrderPaymentId == payment.id && t.Type == PaymentTransactionType.Create)
                .OrderByDescending(t => t.id)
                .Select(t => t.Currency)
                .FirstOrDefaultAsync(cancellationToken);

            return currency ?? (await _settings.GetAsync()).CurrencyCode;
        }

        private async Task<bool> AddOnceAsync(PaymentTransaction transaction)
        {
            if (await _context.PaymentTransactions.AnyAsync(t => t.TransactionReference == transaction.TransactionReference))
                return false;

            _context.PaymentTransactions.Add(transaction);

            try
            {
                await _context.SaveChangesAsync(CancellationToken.None);
                return true;
            }
            catch (DbUpdateException)
            {
                _context.Entry(transaction).State = EntityState.Detached;

                if (await _context.PaymentTransactions.AnyAsync(t => t.TransactionReference == transaction.TransactionReference))
                    return false;

                throw;
            }
        }

        private async Task SaveTransactionAsync(PaymentTransaction transaction)
        {
            try
            {
                await _context.SaveChangesAsync(CancellationToken.None);
            }
            catch (DbUpdateConcurrencyException)
            {
                await _context.Entry(transaction).ReloadAsync();
            }
        }

        private IPaymentProvider FindProvider(PaymentMethod method)
        {
            return _providers.FirstOrDefault(p => p.Method == method) ?? throw NotSupported();
        }

        private PaymentResult Result(OrderPayment payment, IPaymentProvider provider, PaymentStatus status, string messageKey, string? paymentUrl = null)
        {
            return new PaymentResult
            {
                PaymentId = payment.id,
                OrderId = payment.OrderId,
                PaymentMethod = payment.Method,
                Provider = provider.Provider,
                Status = status,
                PaymentUrl = paymentUrl,
                ProviderPaymentId = payment.Reference,
                Message = _translator.Get(messageKey)
            };
        }

        private static PaymentTransaction NewTransaction(OrderPayment payment, PaymentProviderType provider, PaymentTransactionType type, string reference, decimal amount, string currency)
        {
            return new PaymentTransaction
            {
                OrderPaymentId = payment.id,
                Provider = provider,
                Type = type,
                Status = PaymentTransactionStatus.Pending,
                TransactionReference = reference,
                Amount = amount,
                Currency = currency.ToUpperInvariant()
            };
        }

        private static string Reference(string prefix, OrderPayment payment, int number)
        {
            return $"{prefix}-{payment.id}-{number}-{payment.CreateAt:yyyyMMddHHmmss}";
        }

        private static string FailureReference(string providerPaymentId)
        {
            return "failed-" + providerPaymentId;
        }

        private static bool IsSettled(PaymentStatus status)
        {
            return status is PaymentStatus.Paid or PaymentStatus.PartiallyRefunded or PaymentStatus.Refunded;
        }

        private static void EnsureOrderOpen(OrderPayment payment)
        {
            if (payment.Order!.Status == OrderStatus.Cancelled)
                throw OrderCancelled();
        }

        private static AppException OrderCancelled()
        {
            return new ConflictException("This order was cancelled. Nothing was charged; please check out again.").WithKey("checkout.order_cancelled");
        }

        private static AppException AlreadyPaid()
        {
            return new ConflictException("This order is already paid.").WithKey("payments.already_paid");
        }

        private static AppException NotSupported()
        {
            return new ConflictException("This payment method is handled by the store staff.").WithKey("payments.not_supported");
        }
    }
}
