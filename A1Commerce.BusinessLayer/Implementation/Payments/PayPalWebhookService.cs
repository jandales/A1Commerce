using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Core.Exceptions;
using A1Commerce.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace A1Commerce.BusinessLayer.Implementation.Payments
{
    public sealed class PayPalWebhookService : IPayPalWebhookService
    {
        private readonly I25DbContext _context;
        private readonly IPayPalClient _client;
        private readonly IPaymentService _payments;
        private readonly ILogger<PayPalWebhookService> _logger;

        public PayPalWebhookService(IRepository db, IPayPalClient client, IPaymentService payments, ILogger<PayPalWebhookService> logger)
        {
            _context = db.Context;
            _client = client;
            _payments = payments;
            _logger = logger;
        }

        public async Task ProcessAsync(PayPalWebhookHeaders headers, string body, CancellationToken cancellationToken = default)
        {
            if (!headers.IsComplete || JsonNode.Parse(body) is not JsonObject json || !await _client.VerifyWebhookAsync(headers, body, cancellationToken))
            {
                _logger.LogWarning("A PayPal webhook with an invalid signature was refused.");
                throw new UnauthorizedException("The webhook signature is not valid.").WithKey("payments.invalid_signature");
            }

            var eventId = Text(json["id"]);
            var eventType = Text(json["event_type"]);

            if (eventId == null || eventType == null)
                throw new JsonException("The webhook has no id or event type.");

            var webhook = await StoreAsync(eventId, eventType, body, cancellationToken);

            if (webhook.ProcessingStatus is WebhookProcessingStatus.Processed or WebhookProcessingStatus.Ignored)
                return;

            try
            {
                var handled = await HandleAsync(eventType, json["resource"], cancellationToken);
                await FinishAsync(webhook.id, handled ? WebhookProcessingStatus.Processed : WebhookProcessingStatus.Ignored);
            }
            catch (ConflictException ex)
            {
                _logger.LogWarning(ex, "PayPal webhook {EventId} ({EventType}) changed nothing.", eventId, eventType);
                await FinishAsync(webhook.id, WebhookProcessingStatus.Processed);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "PayPal webhook {EventId} ({EventType}) failed.", eventId, eventType);
                await FinishAsync(webhook.id, WebhookProcessingStatus.Failed);
                throw;
            }
        }

        private async Task<bool> HandleAsync(string eventType, JsonNode? resource, CancellationToken cancellationToken)
        {
            switch (eventType)
            {
                case "CHECKOUT.ORDER.APPROVED":
                    return await SyncAsync(Text(resource?["id"]), true, cancellationToken);
                case "PAYMENT.CAPTURE.COMPLETED":
                case "PAYMENT.CAPTURE.PENDING":
                case "PAYMENT.CAPTURE.DENIED":
                case "PAYMENT.CAPTURE.DECLINED":
                    return await SyncAsync(Text(resource?["supplementary_data"]?["related_ids"]?["order_id"]), false, cancellationToken);
                case "PAYMENT.CAPTURE.REFUNDED":
                    return await RecordRefundAsync(resource, cancellationToken);
                default:
                    return false;
            }
        }

        private async Task<bool> SyncAsync(string? payPalOrderId, bool capture, CancellationToken cancellationToken)
        {
            if (payPalOrderId == null)
                return false;

            return await _payments.SyncAsync(PaymentProviderType.PayPal, payPalOrderId, capture, cancellationToken);
        }

        private async Task<bool> RecordRefundAsync(JsonNode? resource, CancellationToken cancellationToken)
        {
            var refundId = Text(resource?["id"]);
            var captureId = CaptureId(resource?["links"] as JsonArray);

            if (refundId == null || captureId == null
                || !decimal.TryParse(Text(resource?["amount"]?["value"]), NumberStyles.Number, CultureInfo.InvariantCulture, out var amount))
                return false;

            return await _payments.RecordRefundAsync(PaymentProviderType.PayPal, captureId, refundId, Text(resource?["custom_id"]), amount, cancellationToken);
        }

        private async Task<PaymentWebhook> StoreAsync(string eventId, string eventType, string body, CancellationToken cancellationToken)
        {
            var existing = await FindAsync(eventId, cancellationToken);

            if (existing != null)
                return existing;

            var webhook = new PaymentWebhook
            {
                Provider = PaymentProviderType.PayPal,
                ProviderEventId = eventId,
                EventType = eventType,
                Payload = body,
                ReceivedAt = DateTime.UtcNow
            };

            _context.PaymentWebhooks.Add(webhook);

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
                return webhook;
            }
            catch (DbUpdateException)
            {
                _context.Entry(webhook).State = EntityState.Detached;
                return await FindAsync(eventId, cancellationToken) ?? throw new ConflictException("The webhook could not be stored.");
            }
        }

        private async Task<PaymentWebhook?> FindAsync(string eventId, CancellationToken cancellationToken)
        {
            return await _context.PaymentWebhooks
                .AsNoTracking()
                .FirstOrDefaultAsync(w => w.Provider == PaymentProviderType.PayPal && w.ProviderEventId == eventId, cancellationToken);
        }

        private async Task FinishAsync(int id, WebhookProcessingStatus status)
        {
            await _context.PaymentWebhooks
                .Where(w => w.id == id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(w => w.ProcessingStatus, status)
                    .SetProperty(w => w.ProcessedAt, (DateTime?)DateTime.UtcNow));
        }

        private static string? CaptureId(JsonArray? links)
        {
            var href = links?.Where(l => Text(l?["rel"]) == "up").Select(l => Text(l?["href"])).FirstOrDefault();
            return href?.TrimEnd('/').Split('/').Last();
        }

        private static string? Text(JsonNode? node)
        {
            return node is JsonValue value && value.TryGetValue<string>(out var text) && text.Length > 0 ? text : null;
        }
    }
}
