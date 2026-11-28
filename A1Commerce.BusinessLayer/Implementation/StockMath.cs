using A1Commerce.Core.Entities;

namespace A1Commerce.BusinessLayer.Implementation
{
    /// <summary>Stock arithmetic, kept free of the database so it can be checked on its own (docs/receiving-implementation.md section 4).</summary>
    public static class StockMath
    {
        /// <summary>
        /// Adds one receipt line to a balance: good units to available, damaged units to damaged, and, when a unit cost
        /// is given, moves the cost to the weighted average over all units on hand (damaged included: they were paid for).
        /// </summary>
        public static void ApplyReceipt(ProductStock stock, int qtyReceived, int qtyDamaged, decimal? unitCost)
        {
            // Stock can't be negative (check constraints), but never let odd old data skew the average.
            var onHandBefore = Math.Max(stock.QtyAvailable + stock.QtyDamaged, 0);

            stock.QtyAvailable += qtyReceived - qtyDamaged;
            stock.QtyDamaged += qtyDamaged;

            if (unitCost is not decimal cost)
                return;

            stock.Cost = stock.Cost is decimal oldCost && onHandBefore + qtyReceived > 0
                ? Math.Round(
                    (oldCost * onHandBefore + cost * qtyReceived) / (onHandBefore + qtyReceived),
                    2,
                    MidpointRounding.AwayFromZero)
                : cost;
        }
    }
}
