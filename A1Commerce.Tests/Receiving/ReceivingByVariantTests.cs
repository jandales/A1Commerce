using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Exceptions;
using A1Commerce.Tests.Infrastructure;
using A1Commerce.Web.Validator;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.Tests.Receiving
{
    /// <summary>
    /// A product with up to two options (Color, Size) is received per variant (Red + SM). A stock row, ledger row or receipt line
    /// holds ProductAttributeId = a value of the first option and ProductAttributeValueId = a value of the second.
    /// </summary>
    [Collection(DatabaseCollection.Name)]
    public class ReceivingByVariantTests
    {
        private readonly DatabaseFixture _db;

        public ReceivingByVariantTests(DatabaseFixture db) => _db = db;

        /// <summary>A product with Color (Red, Blue) as its first option and Size (SM, XL) as its second.</summary>
        private async Task<(int ProductId, int Red, int Blue, int Sm, int Xl)> CreateShirtAsync()
        {
            var product = await _db.CreateProductAsync();
            var unique = Guid.NewGuid().ToString("N")[..8];

            await using var context = _db.CreateContext();
            var color = new Core.Entities.Attribute { Name = $"Color {unique}", Slug = $"color-{unique}" };
            var size = new Core.Entities.Attribute { Name = $"Size {unique}", Slug = $"size-{unique}" };
            context.AddRange(color, size);
            await context.SaveChangesAsync();

            var colorLink = new ProductAttribute
            {
                ProductId = product.id, AttributeId = color.id, DisplayOrder = 1,
                Values = { new ProductAttributeValue { Value = "Red" }, new ProductAttributeValue { Value = "Blue" } }
            };
            var sizeLink = new ProductAttribute
            {
                ProductId = product.id, AttributeId = size.id, DisplayOrder = 2,
                Values = { new ProductAttributeValue { Value = "SM" }, new ProductAttributeValue { Value = "XL" } }
            };
            context.AddRange(colorLink, sizeLink);
            await context.SaveChangesAsync();

            return (product.id, colorLink.Values[0].id, colorLink.Values[1].id, sizeLink.Values[0].id, sizeLink.Values[1].id);
        }

        private async Task<StockReceipt> DraftAsync(params StockReceiptItem[] lines)
        {
            await using var context = _db.CreateContext();
            var receipt = new StockReceipt { Lines = lines.ToList() };
            await _db.Receipts(context).AddAsync(receipt);
            return receipt;
        }

        private static StockReceiptItem Line(int productId, int? first, int? second, int received = 5) =>
            new() { ProductId = productId, ProductAttributeId = first, ProductAttributeValueId = second, QtyReceived = received };

        [Fact]
        public async Task A_product_with_options_needs_a_variant()
        {
            var shirt = await CreateShirtAsync();

            await Assert.ThrowsAsync<BusinessRuleException>(() => DraftAsync(Line(shirt.ProductId, null, null)));
        }

        [Fact]
        public async Task A_product_with_two_options_needs_both_values()
        {
            var shirt = await CreateShirtAsync();

            await Assert.ThrowsAsync<BusinessRuleException>(() => DraftAsync(Line(shirt.ProductId, shirt.Red, null)));
        }

        [Fact]
        public async Task Values_in_the_wrong_option_order_are_rejected()
        {
            var shirt = await CreateShirtAsync();

            await Assert.ThrowsAsync<BusinessRuleException>(() => DraftAsync(Line(shirt.ProductId, shirt.Sm, shirt.Red)));
            await Assert.ThrowsAsync<BusinessRuleException>(() => DraftAsync(Line(shirt.ProductId, shirt.Red, shirt.Blue)));
        }

        [Fact]
        public async Task A_value_of_another_product_is_rejected()
        {
            var shirt = await CreateShirtAsync();
            var other = await CreateShirtAsync();

            await Assert.ThrowsAsync<BusinessRuleException>(() => DraftAsync(Line(shirt.ProductId, other.Red, other.Sm)));
        }

        [Fact]
        public async Task A_product_without_options_cannot_have_a_variant()
        {
            var plain = await _db.CreateProductAsync();

            await Assert.ThrowsAsync<BusinessRuleException>(() => DraftAsync(Line(plain.id, 1, 2)));
        }

        [Fact]
        public async Task A_product_with_one_option_takes_only_the_first_value()
        {
            var shirt = await CreateShirtAsync();
            await using (var context = _db.CreateContext())
            {
                var size = await context.ProductAttributes.SingleAsync(a => a.ProductId == shirt.ProductId && a.DisplayOrder == 2);
                context.Remove(size);
                await context.SaveChangesAsync();
            }

            var draft = await DraftAsync(Line(shirt.ProductId, shirt.Red, null));
            Assert.Equal(shirt.Red, draft.Lines[0].ProductAttributeId);
            Assert.Contains(": Red", draft.Lines[0].VariantName);

            await Assert.ThrowsAsync<BusinessRuleException>(() => DraftAsync(Line(shirt.ProductId, shirt.Red, shirt.Sm)));
        }

        [Fact]
        public async Task Each_variant_has_its_own_balance_and_ledger_rows_and_the_product_shows_the_total()
        {
            var shirt = await CreateShirtAsync();

            var draft = await DraftAsync(Line(shirt.ProductId, shirt.Red, shirt.Sm, 4), Line(shirt.ProductId, shirt.Blue, shirt.Xl, 6));

            var name = draft.Lines[0].VariantName!;
            Assert.StartsWith("Color ", name);
            Assert.Contains(": Red / Size ", name);
            Assert.EndsWith(": SM", name);

            await _db.PostAsync(draft.id);

            await using var context = _db.CreateContext();
            var rows = await context.ProductStocks.Where(s => s.ProductId == shirt.ProductId).ToListAsync();
            Assert.Equal(2, rows.Count);
            Assert.Equal(4, rows.Single(r => r.ProductAttributeId == shirt.Red && r.ProductAttributeValueId == shirt.Sm).QtyAvailable);
            Assert.Equal(6, rows.Single(r => r.ProductAttributeId == shirt.Blue && r.ProductAttributeValueId == shirt.Xl).QtyAvailable);

            var movements = await context.StockMovements.Where(m => m.ProductId == shirt.ProductId).ToListAsync();
            Assert.Equal(2, movements.Count(m => m.ProductAttributeId.HasValue && m.ProductAttributeValueId.HasValue));

            Assert.Equal(10, (await _db.StockOfAsync(shirt.ProductId)).QtyAvailable);

            await using var read = _db.CreateContext();
            var variants = await _db.Stocks(read).GetVariantsAsync(shirt.ProductId);
            Assert.Equal(2, variants.Count);
            Assert.All(variants, v => Assert.Contains(" / ", v.VariantName));
        }

        [Fact]
        public async Task The_same_variant_received_twice_adds_to_one_balance()
        {
            var shirt = await CreateShirtAsync();

            var first = await DraftAsync(Line(shirt.ProductId, shirt.Red, shirt.Sm, 4));
            var second = await DraftAsync(Line(shirt.ProductId, shirt.Red, shirt.Sm, 6));
            await _db.PostAsync(first.id);
            await _db.PostAsync(second.id);

            await using var context = _db.CreateContext();
            var row = await context.ProductStocks.SingleAsync(s => s.ProductId == shirt.ProductId);
            Assert.Equal(10, row.QtyAvailable);
        }

        [Fact]
        public async Task A_saved_receipt_returns_the_variant_and_its_name()
        {
            var shirt = await CreateShirtAsync();
            var draft = await DraftAsync(Line(shirt.ProductId, shirt.Blue, shirt.Sm));

            await using var read = _db.CreateContext();
            var saved = (await _db.Receipts(read).GetByIdAsync(draft.id))!;

            Assert.Equal(shirt.Blue, saved.Lines[0].ProductAttributeId);
            Assert.Equal(shirt.Sm, saved.Lines[0].ProductAttributeValueId);
            Assert.Contains(": Blue / Size ", saved.Lines[0].VariantName);
        }

        [Fact]
        public async Task A_value_with_stock_cannot_be_removed_from_the_product()
        {
            var shirt = await CreateShirtAsync();
            var draft = await DraftAsync(Line(shirt.ProductId, shirt.Red, shirt.Sm));
            await _db.PostAsync(draft.id);

            await using var context = _db.CreateContext();
            var products = new ProductBusinessLayer(new BaseRepository(context), new TestCurrentUser(_db.UserId));
            var product = (await products.GetByIdAsync(shirt.ProductId))!;
            product.Attributes[0].Values.RemoveAll(v => v.id == shirt.Red);

            await Assert.ThrowsAsync<ConflictException>(() => products.UpdateSync(product));
        }

        [Fact]
        public async Task Unposting_takes_back_only_that_variants_units()
        {
            var shirt = await CreateShirtAsync();

            var first = await DraftAsync(Line(shirt.ProductId, shirt.Red, shirt.Sm, 4));
            var second = await DraftAsync(Line(shirt.ProductId, shirt.Blue, shirt.Xl, 6));
            await _db.PostAsync(first.id);
            await _db.PostAsync(second.id);

            await using (var context = _db.CreateContext())
                await _db.Receipts(context).UnpostAsync(first.id);

            await using var read = _db.CreateContext();
            var rows = await read.ProductStocks.Where(s => s.ProductId == shirt.ProductId).ToListAsync();
            Assert.Equal(0, rows.Single(r => r.ProductAttributeId == shirt.Red).QtyAvailable);
            Assert.Equal(6, rows.Single(r => r.ProductAttributeId == shirt.Blue).QtyAvailable);
        }

        [Fact]
        public void The_same_variant_twice_on_a_receipt_is_rejected_but_different_variants_pass()
        {
            var validator = new StockReceiptValidator();
            StockReceiptItem Item(int? first, int? second) => new() { ProductId = 1, ProductAttributeId = first, ProductAttributeValueId = second, QtyReceived = 1 };

            Assert.True(validator.Validate(new StockReceipt { Lines = { Item(1, 2), Item(1, 3) } }).IsValid);
            Assert.False(validator.Validate(new StockReceipt { Lines = { Item(1, 2), Item(1, 2) } }).IsValid);
        }

        [Fact]
        public void A_product_can_have_at_most_two_options()
        {
            var validator = new ProductValidator();
            Product WithOptions(int count) => new()
            {
                Name = "Shirt", Slug = "shirt", CategoryId = 1, RegularPrice = 10m,
                Attributes = Enumerable.Range(1, count).Select(i => new ProductAttribute { AttributeId = i, Values = { new ProductAttributeValue { Value = "x" } } }).ToList()
            };

            Assert.True(validator.Validate(WithOptions(2)).IsValid);
            Assert.False(validator.Validate(WithOptions(3)).IsValid);
        }
    }
}
