using A1Commerce.Core.Auditing;
using A1Commerce.Core.Events;

namespace A1Commerce.Core.Entities
{
    [AuditIgnore]
    [NoModelEvents]
    public class CustomerPasswordResetToken : BaseEntity
    {
        public int CustomerId { get; set; }

        public string TokenHash { get; set; } = string.Empty;

        public DateTime ExpiresAt { get; set; }

        public DateTime? UsedAt { get; set; }
    }
}
