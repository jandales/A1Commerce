using System.Text.Json.Serialization;

namespace A1Commerce.Core.Entities
{
    /// <summary>One product on a stock receipt. A product appears at most once per receipt.</summary>
    public class StockReceiptItem : BaseEntity
    {
        public int StockReceiptId { get; set; }

        public int ProductId { get; set; }

        /// <summary>The first option's value of the variant (Color: Red). Null for a product without options.</summary>
        public int? ProductAttributeId { get; set; }

        /// <summary>The second option's value of the variant (Size: SM). Null when the product has at most one option.</summary>
        public int? ProductAttributeValueId { get; set; }

        /// <summary>Total units that arrived, damaged included. 1 or more.</summary>
        public int QtyReceived { get; set; }

        /// <summary>Of <see cref="QtyReceived"/>, units that arrived damaged. 0 to QtyReceived.</summary>
        public int QtyDamaged { get; set; }

        /// <summary>Price paid per unit; null = unknown (the product's cost is then left unchanged).</summary>
        public decimal? UnitCost { get; set; }

        /// <summary>Product name for display, filled when reading a receipt. Not stored.</summary>
        public string? ProductName { get; set; }

        /// <summary>Variant for display ("Color: Red / Size: SM"), filled when reading a receipt. Not stored.</summary>
        public string? VariantName { get; set; }

        [JsonIgnore]
        public StockReceipt? StockReceipt { get; set; }

        [JsonIgnore]
        public Product? Product { get; set; }

    }
}
