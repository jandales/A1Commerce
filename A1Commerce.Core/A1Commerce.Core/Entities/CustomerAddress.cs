namespace A1Commerce.Core.Entities
{
    public class CustomerAddress : BaseEntity
    {
        public int CustomerId { get; set; }

        public string? Label { get; set; }

        public string Line1 { get; set; } = string.Empty;

        public string? Line2 { get; set; }

        public string City { get; set; } = string.Empty;

        public string? State { get; set; }

        public string? PostalCode { get; set; }

        public string Country { get; set; } = string.Empty;

        public bool IsDefault { get; set; }
    }
}
