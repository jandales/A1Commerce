using System.Text.Json.Serialization;

namespace A1Commerce.Core.Entities
{
    /// <summary>
    /// Current stock of one product (one row per product, created on its first receipt).
    /// Changed only together with a <see cref="StockMovement"/>, in the same transaction.
    /// intConcurrencyId protects it from two writers changing it at the same time.
    /// </summary>
    public class ProductStock : BaseEntity
    {
        public int ProductId { get; set; }

        /// <summary>The first option's value of the variant (Color: Red). Null for a product without options.</summary>
        public int? ProductAttributeId { get; set; }

        /// <summary>The second option's value of the variant (Size: SM). Null when the product has at most one option.</summary>
        public int? ProductAttributeValueId { get; set; }

        /// <summary>Variant for display ("Color: Red / Size: SM"), filled when listing a product's variants. Not stored.</summary>
        public string? VariantName { get; set; }

        /// <summary>Sellable units.</summary>
        public int QtyAvailable { get; set; }

        /// <summary>Units on hand that cannot be sold.</summary>
        public int QtyDamaged { get; set; }

        /// <summary>Weighted-average unit cost over units on hand; null = unknown.</summary>
        public decimal? Cost { get; set; }

        [JsonIgnore]
        public Product? Product { get; set; }

    }
}
