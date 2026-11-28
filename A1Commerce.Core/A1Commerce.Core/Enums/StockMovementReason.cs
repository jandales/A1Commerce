namespace A1Commerce.Core.Enums
{
    /// <summary>Why a stock balance changed. Stored as an int; Adjustment, Sold and Voided come with later features.</summary>
    public enum StockMovementReason
    {
        /// <summary>Units arrived on a posted stock receipt.</summary>
        Received = 0
    }
}
