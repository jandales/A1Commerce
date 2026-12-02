using System.Text.Json.Serialization;

namespace A1Commerce.Core.Entities
{
    public class OrderItem : BaseEntity
    {
        public int OrderId { get; set; }

        public int ProductId { get; set; }

        public int? ProductAttributeId { get; set; }

        public int? ProductAttributeValueId { get; set; }

        public string ProductName { get; set; } = string.Empty;

        public string? VariantName { get; set; }

        public int Quantity { get; set; }

        public decimal UnitPrice { get; set; }

        public decimal LineTotal { get; set; }

        public decimal? UnitCost { get; set; }

        [JsonIgnore]
        public Order? Order { get; set; }

        [JsonIgnore]
        public Product? Product { get; set; }
    }
}
