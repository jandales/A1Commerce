namespace A1Commerce.Core.Enums
{
    /// <summary>Life cycle of a stock receipt. Stored as an int.</summary>
    public enum ReceiptStatus
    {
        /// <summary>Being counted: lines can change, stock is untouched.</summary>
        Draft = 0,

        /// <summary>Added to stock. Read-only.</summary>
        Posted = 1
    }
}
