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
        /// <summary>Takes one receipt line back out of a balance. False (balance untouched) when those units are no longer on hand.</summary>
        public static bool TryReverseReceipt(ProductStock stock, int qtyReceived, int qtyDamaged, decimal? unitCost)
        {
            var good = qtyReceived - qtyDamaged;
            if (stock.QtyAvailable < good || stock.QtyDamaged < qtyDamaged)
                return false;

            var onHandBefore = stock.QtyAvailable + stock.QtyDamaged;
            var remaining = onHandBefore - qtyReceived;

            stock.QtyAvailable -= good;
            stock.QtyDamaged -= qtyDamaged;

            // Undo the weighted average; a line without a cost never moved it.
            if (unitCost is decimal cost && stock.Cost is decimal oldCost)
                stock.Cost = remaining > 0
                    ? Math.Round(Math.Max((oldCost * onHandBefore - cost * qtyReceived) / remaining, 0), 2, MidpointRounding.AwayFromZero)
                    : null;

            return true;
        }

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
