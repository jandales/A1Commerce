namespace A1Commerce.Core.Entities
{
    [A1Commerce.Core.Auditing.AuditIgnore]
    [A1Commerce.Core.Events.NoModelEvents]
    public class CustomerEmailVerificationToken : BaseEntity
    {
        public int CustomerId { get; set; }

        public string TokenHash { get; set; } = string.Empty;

        public DateTime ExpiresAt { get; set; }

        public DateTime? UsedAt { get; set; }
    }
}
