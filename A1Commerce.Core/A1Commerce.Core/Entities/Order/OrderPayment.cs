using System.Text.Json.Serialization;
using A1Commerce.Core.Enums;

namespace A1Commerce.Core.Entities
{
    public class OrderPayment : BaseEntity
    {
        public int OrderId { get; set; }

        public PaymentMethod Method { get; set; }

        public PaymentStatus Status { get; set; }

        public decimal Amount { get; set; }

        public string? Reference { get; set; }

        public DateTime? PaidAt { get; set; }

        public int? RecordedByUserId { get; set; }

        [JsonIgnore]
        public Order? Order { get; set; }
    }
}
