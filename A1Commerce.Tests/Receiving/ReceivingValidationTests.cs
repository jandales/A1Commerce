using A1Commerce.Core.Entities;
using A1Commerce.Web.Validator;

namespace A1Commerce.Tests.Receiving
{
    public class ReceivingValidationTests
    {
        private readonly StockReceiptValidator _receipt = new();
        private readonly VendorValidator _vendor = new();

        private static StockReceipt ReceiptWith(params StockReceiptItem[] lines) => new() { Lines = lines.ToList() };

        private static StockReceiptItem Line(int productId = 1, int received = 10, int damaged = 0, decimal? cost = null) =>
            new() { ProductId = productId, QtyReceived = received, QtyDamaged = damaged, UnitCost = cost };

        [Fact]
        public void A_valid_receipt_passes()
        {
            Assert.True(_receipt.Validate(ReceiptWith(Line(1, 10, 2, 9.99m), Line(2, 1))).IsValid);
        }

        [Fact]
        public void An_empty_draft_is_allowed()
        {
            Assert.True(_receipt.Validate(ReceiptWith()).IsValid);
        }

        [Theory]
        [InlineData(10, 11, null)]   // damaged > received
        [InlineData(0, 0, null)]     // received < 1
        [InlineData(10, -1, null)]   // negative damaged
        [InlineData(10, 0, -0.01)]   // negative cost
        [InlineData(10, 0, 1.005)]   // more than 2 decimals
        public void Bad_line_quantities_or_costs_are_rejected(int received, int damaged, double? cost)
        {
            var result = _receipt.Validate(ReceiptWith(Line(1, received, damaged, (decimal?)cost)));

            Assert.False(result.IsValid);
        }

        [Fact]
        public void The_same_product_twice_is_rejected()
        {
            var result = _receipt.Validate(ReceiptWith(Line(1, 5), Line(1, 3)));

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(StockReceipt.Lines));
        }

        [Fact]
        public void A_received_date_in_the_future_is_rejected()
        {
            var receipt = ReceiptWith(Line());
            receipt.ReceivedAt = DateOnly.FromDateTime(DateTime.Now).AddDays(1);

            Assert.False(_receipt.Validate(receipt).IsValid);
        }

        [Fact]
        public void Reference_longer_than_100_is_rejected()
        {
            var receipt = ReceiptWith(Line());
            receipt.Reference = new string('x', 101);

            Assert.False(_receipt.Validate(receipt).IsValid);
        }

        [Fact]
        public void Vendor_needs_a_name_and_a_valid_email()
        {
            Assert.False(_vendor.Validate(new Vendor { Name = "" }).IsValid);
            Assert.False(_vendor.Validate(new Vendor { Name = "Acme", Email = "not-an-email" }).IsValid);
            Assert.True(_vendor.Validate(new Vendor { Name = "Acme", Email = "sales@acme.test" }).IsValid);
        }
    }
}
