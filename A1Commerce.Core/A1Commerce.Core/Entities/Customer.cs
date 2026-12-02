using System.Text.Json.Serialization;
using A1Commerce.Core.Auditing;

namespace A1Commerce.Core.Entities
{
    public class Customer : BaseEntity
    {
        public string Name { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        public string NormalizedEmail { get; set; } = string.Empty;

        [AuditIgnore]
        [JsonIgnore]
        public string PasswordHash { get; set; } = string.Empty;

        public string? Phone { get; set; }

        public bool IsActive { get; set; } = true;

        public bool IsSigned { get; set; }

        public ICollection<CustomerAddress> Addresses { get; set; } = new List<CustomerAddress>();
    }
}
