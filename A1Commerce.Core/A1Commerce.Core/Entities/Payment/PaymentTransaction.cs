using System.Text.Json.Serialization;
using A1Commerce.Core.Auditing;
using A1Commerce.Core.Enums;
using A1Commerce.Core.Events;

namespace A1Commerce.Core.Entities
{
    [AuditIgnore]
    [NoModelEvents]
    public class PaymentTransaction : BaseEntity
    {
        public int OrderPaymentId { get; set; }

        public PaymentProviderType Provider { get; set; }

        public PaymentTransactionType Type { get; set; }

        public PaymentTransactionStatus Status { get; set; }

        public string TransactionReference { get; set; } = string.Empty;

        public string? ProviderTransactionId { get; set; }

        public decimal Amount { get; set; }

        public string Currency { get; set; } = string.Empty;

        public string? ResponseCode { get; set; }

        [JsonIgnore]
        public OrderPayment? OrderPayment { get; set; }
    }
}
