using System.Text.Json.Serialization;

namespace A1Commerce.Core.Entities
{
    public class OrderAddress : BaseEntity
    {
        public int OrderId { get; set; }

        public string FirstName { get; set; } = string.Empty;

        public string LastName { get; set; } = string.Empty;

        public string? Email { get; set; }

        public string Phone { get; set; } = string.Empty;

        public string Line1 { get; set; } = string.Empty;

        public string? Line2 { get; set; }

        public string City { get; set; } = string.Empty;

        public string? State { get; set; }

        public string? PostalCode { get; set; }

        public string Country { get; set; } = string.Empty;

        [JsonIgnore]
        public Order? Order { get; set; }
    }
}
