using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.Entities;

namespace A1Commerce.Tests.Receiving
{
    public class StockMathTests
    {
        [Fact]
        public void Reversing_a_receipt_restores_quantities_and_cost()
        {
            var stock = new ProductStock { QtyAvailable = 10, Cost = 100m };
            StockMath.ApplyReceipt(stock, qtyReceived: 10, qtyDamaged: 2, unitCost: 200m);

            Assert.True(StockMath.TryReverseReceipt(stock, 10, 2, 200m));

            Assert.Equal(10, stock.QtyAvailable);
            Assert.Equal(0, stock.QtyDamaged);
            Assert.Equal(100m, stock.Cost);
        }

        [Fact]
        public void Reversing_is_refused_when_the_units_are_gone()
        {
            var stock = new ProductStock { QtyAvailable = 3 };

            Assert.False(StockMath.TryReverseReceipt(stock, 10, 0, null));
            Assert.Equal(3, stock.QtyAvailable);
        }

        [Fact]
        public void Good_units_go_to_available_and_damaged_units_to_damaged()
        {
            var stock = new ProductStock();

            StockMath.ApplyReceipt(stock, qtyReceived: 50, qtyDamaged: 2, unitCost: null);

            Assert.Equal(48, stock.QtyAvailable);
            Assert.Equal(2, stock.QtyDamaged);
        }

        [Fact]
        public void Cost_becomes_the_weighted_average_over_units_on_hand()
        {
            var stock = new ProductStock { QtyAvailable = 10, Cost = 100m };

            StockMath.ApplyReceipt(stock, qtyReceived: 10, qtyDamaged: 0, unitCost: 200m);

            Assert.Equal(150m, stock.Cost);
        }

        [Fact]
        public void First_cost_is_the_unit_cost()
        {
            var stock = new ProductStock { QtyAvailable = 5 };

            StockMath.ApplyReceipt(stock, qtyReceived: 10, qtyDamaged: 0, unitCost: 12.5m);

            Assert.Equal(12.5m, stock.Cost);
        }

        [Fact]
        public void A_line_without_unit_cost_leaves_cost_unchanged()
        {
            var stock = new ProductStock { QtyAvailable = 10, Cost = 100m };

            StockMath.ApplyReceipt(stock, qtyReceived: 10, qtyDamaged: 0, unitCost: null);

            Assert.Equal(100m, stock.Cost);
            Assert.Equal(20, stock.QtyAvailable);
        }

        [Fact]
        public void Damaged_units_count_in_the_average()
        {
            // On hand: 8 available + 2 damaged = 10 at 100. Received 10 (4 damaged) at 200.
            var stock = new ProductStock { QtyAvailable = 8, QtyDamaged = 2, Cost = 100m };

            StockMath.ApplyReceipt(stock, qtyReceived: 10, qtyDamaged: 4, unitCost: 200m);

            Assert.Equal(150m, stock.Cost);
            Assert.Equal(14, stock.QtyAvailable);
            Assert.Equal(6, stock.QtyDamaged);
        }

        [Fact]
        public void Average_is_rounded_to_two_decimals_away_from_zero()
        {
            // (1 x 10.00 + 2 x 10.01) / 3 = 10.00666... -> 10.01
            var stock = new ProductStock { QtyAvailable = 1, Cost = 10.00m };

            StockMath.ApplyReceipt(stock, qtyReceived: 2, qtyDamaged: 0, unitCost: 10.01m);

            Assert.Equal(10.01m, stock.Cost);
        }

        [Fact]
        public void Negative_on_hand_from_old_data_is_treated_as_zero()
        {
            var stock = new ProductStock { QtyAvailable = -5, Cost = 100m };

            StockMath.ApplyReceipt(stock, qtyReceived: 10, qtyDamaged: 0, unitCost: 200m);

            Assert.Equal(200m, stock.Cost);
        }
    }
}
