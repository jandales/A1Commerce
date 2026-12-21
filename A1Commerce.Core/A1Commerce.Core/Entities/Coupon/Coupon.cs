using A1Commerce.Core.Auditing;
using A1Commerce.Core.Enums;

namespace A1Commerce.Core.Entities
{
    public class Coupon : BaseEntity
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public CouponType Type { get; set; }
        public decimal Amount { get; set; }
        public decimal MinSpend { get; set; }
        public decimal MaxDiscount { get; set; }
        public int UsageLimit { get; set; }
        public int PerCustomerLimit { get; set; }

        [AuditIgnore]
        public int UsageCount { get; set; }

        public DateTime? StartsAt { get; set; }
        public DateTime? ExpiresAt { get; set; }
        public bool IsActive { get; set; } = true;
        public List<CouponProduct> Products { get; set; } = new();
    }
}
