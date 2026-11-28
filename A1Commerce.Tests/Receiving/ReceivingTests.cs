using A1Commerce.Core.Enums;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Exceptions;
using A1Commerce.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.Tests.Receiving
{
    /// <summary>Acceptance criteria of docs/receiving-implementation.md section 11, against a real SQL Server database.</summary>
    [Collection(DatabaseCollection.Name)]
    public class ReceivingTests
    {
        private readonly DatabaseFixture _db;

        public ReceivingTests(DatabaseFixture db) => _db = db;

        // ---------- drafts ----------

        [Fact]
        public async Task Saving_a_draft_does_not_change_stock_and_server_fields_are_set()
        {
            var product = await _db.CreateProductAsync();

            await using var context = _db.CreateContext();
            var receipt = new StockReceipt
            {
                Number = "HACKED",
                Status = ReceiptStatus.Posted,     // ignored
                PostedAt = DateTime.UtcNow,        // ignored
                Lines = { new StockReceiptItem { ProductId = product.id, QtyReceived = 5 } }
            };
            await _db.Receipts(context).AddAsync(receipt);

            Assert.Matches(@"^RCV-\d{6,}$", receipt.Number);
            Assert.Equal(ReceiptStatus.Draft, receipt.Status);
            Assert.False(receipt.IsPosted);
            Assert.Null(receipt.PostedAt);
            Assert.Equal(_db.UserId, receipt.CreatedByUserId);
            Assert.Equal(DateOnly.FromDateTime(DateTime.Now), receipt.ReceivedAt);
            Assert.Equal(product.Name, receipt.Lines[0].ProductName);

            var stock = await _db.StockOfAsync(product.id);
            Assert.Equal(0, stock.QtyAvailable);
            Assert.Equal(0, stock.id);   // no balance row yet
        }

        [Fact]
        public async Task Two_receipts_get_different_numbers()
        {
            var product = await _db.CreateProductAsync();

            var a = await _db.CreateDraftAsync(null, (product.id, 1, 0, null));
            var b = await _db.CreateDraftAsync(null, (product.id, 1, 0, null));

            Assert.NotEqual(a.Number, b.Number);
        }

        [Fact]
        public async Task Editing_a_draft_replaces_lines_keeps_matching_ids_and_does_not_change_stock()
        {
            var kept = await _db.CreateProductAsync();
            var removed = await _db.CreateProductAsync();
            var added = await _db.CreateProductAsync();
            var draft = await _db.CreateDraftAsync(null, (kept.id, 5, 0, null), (removed.id, 3, 0, null));
            var keptLineId = draft.Lines.Single(l => l.ProductId == kept.id).id;

            await using (var context = _db.CreateContext())
            {
                await _db.Receipts(context).UpdateSync(new StockReceipt
                {
                    id = draft.id,
                    Reference = "INV-0459",
                    Lines =
                    {
                        new StockReceiptItem { ProductId = kept.id, QtyReceived = 7, QtyDamaged = 1 },
                        new StockReceiptItem { ProductId = added.id, QtyReceived = 2 }
                    }
                });
            }

            await using var read = _db.CreateContext();
            var saved = (await _db.Receipts(read).GetByIdAsync(draft.id))!;

            Assert.Equal("INV-0459", saved.Reference);
            Assert.Equal(draft.Number, saved.Number);
            Assert.Equal(ReceiptStatus.Draft, saved.Status);
            Assert.Equal(new[] { kept.id, added.id }.OrderBy(x => x), saved.Lines.Select(l => l.ProductId).OrderBy(x => x));
            Assert.Equal(keptLineId, saved.Lines.Single(l => l.ProductId == kept.id).id);
            Assert.Equal(7, saved.Lines.Single(l => l.ProductId == kept.id).QtyReceived);
            Assert.Equal(0, (await _db.StockOfAsync(kept.id)).QtyAvailable);
        }

        [Fact]
        public async Task Deleting_a_draft_removes_it_and_its_lines()
        {
            var product = await _db.CreateProductAsync();
            var draft = await _db.CreateDraftAsync(null, (product.id, 5, 0, null));

            await using (var context = _db.CreateContext())
                await _db.Receipts(context).DeleteAsync(new StockReceipt { id = draft.id });

            await using var read = _db.CreateContext();
            Assert.False(await read.StockReceipts.AnyAsync(r => r.id == draft.id));
            Assert.False(await read.StockReceiptItems.AnyAsync(l => l.StockReceiptId == draft.id));
        }

        // ---------- posting ----------

        [Fact]
        public async Task Posting_adds_stock_and_writes_one_movement_per_line()
        {
            var vendor = await _db.CreateVendorAsync();
            var shirt = await _db.CreateProductAsync();
            var jacket = await _db.CreateProductAsync();
            var draft = await _db.CreateDraftAsync(vendor.id, (shirt.id, 50, 2, null), (jacket.id, 24, 0, null));

            var posted = await _db.PostAsync(draft.id);

            Assert.Equal(ReceiptStatus.Posted, posted.Status);
            Assert.True(posted.IsPosted);
            Assert.NotNull(posted.PostedAt);
            Assert.Equal(_db.UserId, posted.PostedByUserId);

            var shirtStock = await _db.StockOfAsync(shirt.id);
            Assert.Equal(48, shirtStock.QtyAvailable);
            Assert.Equal(2, shirtStock.QtyDamaged);

            var jacketStock = await _db.StockOfAsync(jacket.id);
            Assert.Equal(24, jacketStock.QtyAvailable);
            Assert.Equal(0, jacketStock.QtyDamaged);

            await using var read = _db.CreateContext();
            var movements = await read.StockMovements.Where(m => m.StockReceiptId == draft.id).ToListAsync();
            Assert.Equal(2, movements.Count);

            var shirtMove = movements.Single(m => m.ProductId == shirt.id);
            Assert.Equal(StockMovementReason.Received, shirtMove.Reason);
            Assert.Equal(48, shirtMove.AvailableChange);
            Assert.Equal(2, shirtMove.DamagedChange);
            Assert.Equal(48, shirtMove.AvailableAfter);
            Assert.Equal(2, shirtMove.DamagedAfter);
            Assert.Equal(_db.UserId, shirtMove.UserId);
            Assert.Contains(vendor.Name, shirtMove.Note);
            Assert.Contains("INV-0458", shirtMove.Note);
        }

        [Fact]
        public async Task Movement_after_balances_follow_earlier_stock()
        {
            var product = await _db.CreateProductAsync();
            await _db.PostAsync((await _db.CreateDraftAsync(null, (product.id, 10, 1, null))).id);
            var second = await _db.CreateDraftAsync(null, (product.id, 5, 2, null));

            await _db.PostAsync(second.id);

            await using var read = _db.CreateContext();
            var move = await read.StockMovements.SingleAsync(m => m.StockReceiptId == second.id);
            Assert.Equal(12, move.AvailableAfter);   // 9 + 3
            Assert.Equal(3, move.DamagedAfter);      // 1 + 2
        }

        [Fact]
        public async Task Weighted_cost_across_receipts()
        {
            var product = await _db.CreateProductAsync();

            await _db.PostAsync((await _db.CreateDraftAsync(null, (product.id, 10, 0, 100m))).id);
            Assert.Equal(100m, (await _db.StockOfAsync(product.id)).Cost);   // first receipt takes the unit cost

            await _db.PostAsync((await _db.CreateDraftAsync(null, (product.id, 10, 0, 200m))).id);
            Assert.Equal(150m, (await _db.StockOfAsync(product.id)).Cost);

            await _db.PostAsync((await _db.CreateDraftAsync(null, (product.id, 10, 0, null))).id);
            var stock = await _db.StockOfAsync(product.id);
            Assert.Equal(150m, stock.Cost);                                   // no unit cost: unchanged
            Assert.Equal(30, stock.QtyAvailable);
        }

        [Fact]
        public async Task Posting_twice_changes_stock_once()
        {
            var product = await _db.CreateProductAsync();
            var draft = await _db.CreateDraftAsync(null, (product.id, 10, 0, null));

            await _db.PostAsync(draft.id);
            var second = await Assert.ThrowsAsync<ConflictException>(() => _db.PostAsync(draft.id));

            Assert.Equal(409, second.StatusCode);
            Assert.Equal(10, (await _db.StockOfAsync(product.id)).QtyAvailable);
        }

        [Fact]
        public async Task Concurrent_posts_of_the_same_receipt_change_stock_once()
        {
            var product = await _db.CreateProductAsync();
            var draft = await _db.CreateDraftAsync(null, (product.id, 10, 0, null));

            var attempts = Enumerable.Range(0, 5).Select(_ => Task.Run(async () =>
            {
                try
                {
                    await _db.PostAsync(draft.id);
                    return true;
                }
                catch (ConflictException)
                {
                    return false;
                }
            }));
            var results = await Task.WhenAll(attempts);

            Assert.Equal(1, results.Count(posted => posted));
            Assert.Equal(10, (await _db.StockOfAsync(product.id)).QtyAvailable);

            await using var read = _db.CreateContext();
            Assert.Equal(1, await read.StockMovements.CountAsync(m => m.StockReceiptId == draft.id));
        }

        [Fact]
        public async Task Concurrent_posts_of_different_receipts_for_the_same_product_both_count()
        {
            var product = await _db.CreateProductAsync();
            var drafts = new List<StockReceipt>();
            for (var i = 0; i < 8; i++)
                drafts.Add(await _db.CreateDraftAsync(null, (product.id, 10, 1, 100m + i * 10)));

            await Task.WhenAll(drafts.Select(d => Task.Run(() => _db.PostAsync(d.id))));

            var stock = await _db.StockOfAsync(product.id);
            Assert.Equal(72, stock.QtyAvailable);
            Assert.Equal(8, stock.QtyDamaged);

            // The ledger tells the same story as the balance.
            await using var read = _db.CreateContext();
            var last = await read.StockMovements.Where(m => m.ProductId == product.id).OrderByDescending(m => m.id).FirstAsync();
            Assert.Equal(stock.QtyAvailable, last.AvailableAfter);
            Assert.Equal(stock.QtyDamaged, last.DamagedAfter);
        }

        [Fact]
        public async Task An_empty_draft_cannot_be_posted()
        {
            var draft = await _db.CreateDraftAsync(null);

            var error = await Assert.ThrowsAsync<BusinessRuleException>(() => _db.PostAsync(draft.id));

            Assert.Equal("receipts.empty", error.MessageKey);
        }

        [Fact]
        public async Task Posting_an_unknown_receipt_is_404()
        {
            await Assert.ThrowsAsync<NotFoundException>(() => _db.PostAsync(int.MaxValue));
        }

        [Fact]
        public async Task A_posted_receipt_cannot_be_edited_or_deleted()
        {
            var product = await _db.CreateProductAsync();
            var draft = await _db.CreateDraftAsync(null, (product.id, 10, 0, null));
            await _db.PostAsync(draft.id);

            await using var context = _db.CreateContext();
            var receipts = _db.Receipts(context);

            await Assert.ThrowsAsync<ConflictException>(() => receipts.UpdateSync(new StockReceipt
            {
                id = draft.id,
                Lines = { new StockReceiptItem { ProductId = product.id, QtyReceived = 99 } }
            }));
            await Assert.ThrowsAsync<ConflictException>(() => receipts.DeleteAsync(new StockReceipt { id = draft.id }));

            Assert.Equal(10, (await _db.StockOfAsync(product.id)).QtyAvailable);
        }

        // ---------- references ----------

        [Fact]
        public async Task An_unknown_product_is_rejected()
        {
            await Assert.ThrowsAsync<BusinessRuleException>(() => _db.CreateDraftAsync(null, (int.MaxValue, 1, 0, null)));
        }

        [Fact]
        public async Task An_inactive_vendor_cannot_be_picked()
        {
            var product = await _db.CreateProductAsync();
            var inactive = await _db.CreateVendorAsync(isActive: false);

            var error = await Assert.ThrowsAsync<BusinessRuleException>(
                () => _db.CreateDraftAsync(inactive.id, (product.id, 1, 0, null)));

            Assert.True(error.Errors!.ContainsKey(nameof(StockReceipt.VendorId)));
        }

        [Fact]
        public async Task A_draft_may_keep_a_vendor_deactivated_after_it_was_picked()
        {
            var product = await _db.CreateProductAsync();
            var vendor = await _db.CreateVendorAsync();
            var draft = await _db.CreateDraftAsync(vendor.id, (product.id, 1, 0, null));

            await using (var context = _db.CreateContext())
            {
                var v = await context.Vendors.SingleAsync(x => x.id == vendor.id);
                v.IsActive = false;
                await context.SaveChangesAsync();
            }

            await using var update = _db.CreateContext();
            await _db.Receipts(update).UpdateSync(new StockReceipt
            {
                id = draft.id,
                VendorId = vendor.id,
                Note = "still counting",
                Lines = { new StockReceiptItem { ProductId = product.id, QtyReceived = 2 } }
            });
        }

        [Fact]
        public async Task A_vendor_with_receipts_cannot_be_deleted()
        {
            var product = await _db.CreateProductAsync();
            var vendor = await _db.CreateVendorAsync();
            await _db.CreateDraftAsync(vendor.id, (product.id, 1, 0, null));

            await using var context = _db.CreateContext();
            await Assert.ThrowsAsync<DbUpdateException>(() => _db.Vendors(context).DeleteAsync(new Vendor { id = vendor.id }));
        }

        [Fact]
        public async Task Vendor_names_are_unique_ignoring_case()
        {
            var vendor = await _db.CreateVendorAsync();

            await using var context = _db.CreateContext();
            await Assert.ThrowsAsync<DbUpdateException>(
                () => _db.Vendors(context).AddAsync(new Vendor { Name = vendor.Name.ToUpperInvariant() }));
        }

        [Fact]
        public async Task A_product_with_receipt_history_cannot_be_deleted()
        {
            var product = await _db.CreateProductAsync();
            await _db.CreateDraftAsync(null, (product.id, 1, 0, null));

            await using var context = _db.CreateContext();
            context.Products.Remove(await context.Products.SingleAsync(p => p.id == product.id));

            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }

        [Fact]
        public async Task Database_check_constraints_back_up_the_validators()
        {
            var product = await _db.CreateProductAsync();
            var draft = await _db.CreateDraftAsync(null, (product.id, 5, 0, null));

            await using var context = _db.CreateContext();
            var line = await context.StockReceiptItems.SingleAsync(l => l.StockReceiptId == draft.id);
            line.QtyDamaged = 6;

            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }

        [Fact]
        public async Task Stock_of_an_unknown_product_is_404()
        {
            await Assert.ThrowsAsync<NotFoundException>(() => _db.StockOfAsync(int.MaxValue));
        }
    }
}
