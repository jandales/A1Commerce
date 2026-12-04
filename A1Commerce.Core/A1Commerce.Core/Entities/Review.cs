using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace A1Commerce.Core.Entities
{
    public class Review : BaseEntity
    {
        public int ProductId { get; set; }
        public int CustomerId { get; set; }
        public int? OrderId { get; set; }
        public int Rating { get; set; }
        public string Comment { get; set; } = string.Empty;
        public bool IsBlocked { get; set; }

        // Filled by the list query only.
        [NotMapped]
        public string? ProductName { get; set; }

        [NotMapped]
        public string? CustomerName { get; set; }

        [JsonIgnore]
        public Product? Product { get; set; }

        [JsonIgnore]
        public Customer? Customer { get; set; }
    }
}
