namespace A1Commerce.Core.Enums
{
    /// <summary>Where a stock receipt comes from. Stored as an int.</summary>
    public enum ReceiptSourceType
    {
        /// <summary>Stock received without an order, e.g. a walk-in delivery.</summary>
        Direct = 0,

        /// <summary>Stock received against a purchase order; the order number goes in Reference.</summary>
        PurchaseOrder = 1
    }
}
