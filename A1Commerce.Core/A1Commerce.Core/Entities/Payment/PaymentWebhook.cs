using A1Commerce.Core.Auditing;
using A1Commerce.Core.Enums;
using A1Commerce.Core.Events;

namespace A1Commerce.Core.Entities
{
    [AuditIgnore]
    [NoModelEvents]
    public class PaymentWebhook : BaseEntity
    {
        public PaymentProviderType Provider { get; set; }

        public string ProviderEventId { get; set; } = string.Empty;

        public string EventType { get; set; } = string.Empty;

        public string Payload { get; set; } = string.Empty;

        public WebhookProcessingStatus ProcessingStatus { get; set; }

        public DateTime ReceivedAt { get; set; }

        public DateTime? ProcessedAt { get; set; }
    }
}
