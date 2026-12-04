using System.Text.Json.Serialization;

namespace A1Commerce.Core.Entities
{
    public class CouponUsage : BaseEntity
    {
        public int CouponId { get; set; }
        public int OrderId { get; set; }
        public int? CustomerId { get; set; }
        public string Code { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public bool IsCancelled { get; set; }

        [JsonIgnore]
        public Coupon? Coupon { get; set; }
    }
}
