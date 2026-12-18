using A1Commerce.Core.Enums;
using System.Text.Json.Serialization;
using A1Commerce.Core.Events;

namespace A1Commerce.Core.Entities
{
    /// <summary>
    /// Append-only stock ledger: one row per change of a product's balance, never updated or deleted.
    /// No model events (high volume, and it is itself the history); audit rows still apply.
    /// </summary>
    [NoModelEvents]
    public class StockMovement : BaseEntity
    {
        public int ProductId { get; set; }

        /// <summary>The first option's value of the variant (Color: Red). Null for a product without options.</summary>
        public int? ProductAttributeId { get; set; }

        /// <summary>The second option's value of the variant (Size: SM). Null when the product has at most one option.</summary>
        public int? ProductAttributeValueId { get; set; }

        /// <summary>Variant for display ("Color: Red / Size: SM"), filled when listing movements. Not stored.</summary>
        public string? VariantName { get; set; }

        public StockMovementReason Reason { get; set; }

        /// <summary>Signed change of available units.</summary>
        public int AvailableChange { get; set; }

        /// <summary>Signed change of damaged units.</summary>
        public int DamagedChange { get; set; }

        /// <summary>Available units after this movement.</summary>
        public int AvailableAfter { get; set; }

        /// <summary>Damaged units after this movement.</summary>
        public int DamagedAfter { get; set; }

        public int? StockReceiptId { get; set; }

        public int? OrderId { get; set; }

        public string? Note { get; set; }

        /// <summary>Who caused the movement.</summary>
        public int? UserId { get; set; }

        [JsonIgnore]
        public Product? Product { get; set; }


        [JsonIgnore]
        public StockReceipt? StockReceipt { get; set; }
    }
}
