using A1Commerce.Core.Enums;
using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.Auth;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Exceptions;
using A1Commerce.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation
{
    /// <summary>
    /// Stock receipts (docs/receiving-implementation.md). A receipt is created and edited as a Draft without touching
    /// stock, then posted once: every line is added to its product's balance and written to the ledger in one transaction.
    /// Field rules are in StockReceiptValidator; this class checks what needs the database and owns the server-set fields
    /// (Number, Status, CreatedBy, Posted*), ignoring whatever a client sends for them.
    /// </summary>
    public class StockReceiptBusinessLayer : BaseBusinessLayer<StockReceipt>, IStockReceiptBusinessLayer
    {
        // Balances are read under lock (LockStocksAsync), so these are a backstop: SQL Server errors and concurrency
        // conflicts after which a post is simply tried again (deadlock victim, unique-index clash on a new balance row).
        private const int Deadlock = 1205;
        private const int UniqueIndexViolation = 2601;
        private const int UniqueConstraintViolation = 2627;
        private const int MaxPostAttempts = 3;

        private readonly ICurrentUser _currentUser;

        public StockReceiptBusinessLayer(IRepository db, ICurrentUser currentUser) : base(db)
        {
            _currentUser = currentUser;
        }

        /// <summary>The receipt with its vendor and lines (with product names).</summary>
        public override async Task<StockReceipt?> GetByIdAsync(int id)
        {
            var receipt = await _dbSet
                .AsNoTracking()
                .Include(r => r.Vendor)
                .Include(r => r.Lines.OrderBy(l => l.id))
                    .ThenInclude(l => l.Product)
                .FirstOrDefaultAsync(r => r.id == id);

            if (receipt == null)
                return null;

            var variants = await VariantNames.LoadAsync(_context, receipt.Lines.Select(l => (l.ProductAttributeId, l.ProductAttributeValueId)));

            foreach (var line in receipt.Lines)
            {
                line.ProductName = line.Product?.Name;
                line.Product = null;
                line.VariantName = variants.GetValueOrDefault((line.ProductAttributeId, line.ProductAttributeValueId));
            }

            return receipt;
        }

        /// <summary>The list shows the vendor; lines are loaded only on the detail.</summary>
        protected override IQueryable<StockReceipt> ListQuery() => _dbSet.AsNoTracking().Include(r => r.Vendor);

        /// <summary>Creates a Draft with its lines. Stock is not changed.</summary>
        public override async Task AddAsync(StockReceipt entity)
        {
            // Only reached through admin-only endpoints, so someone is always signed in.
            var userId = _currentUser.Id!.Value;
            var productNames = await EnsureReferencesExistAsync(entity, currentVendorId: null);

            entity.id = 0;
            entity.Status = ReceiptStatus.Draft;
            entity.CreatedByUserId = userId;
            entity.PostedByUserId = null;
            entity.PostedAt = null;
            entity.Vendor = null;

            if (entity.ReceivedAt == default)
                entity.ReceivedAt = Today();

            foreach (var line in entity.Lines)
            {
                line.id = 0;
                line.StockReceiptId = 0;
                line.StockReceipt = null;
                line.Product = null;
            }

            entity.Number = await NextNumberAsync();

            await base.AddAsync(entity);

            await FillNamesAsync(entity.Lines, productNames);
        }

        /// <summary>
        /// Replaces a Draft's header and lines with what was sent (lines are matched by product, so unchanged lines keep
        /// their ids). 409 when the receipt is posted.
        /// </summary>
        public override async Task UpdateSync(StockReceipt entity)
        {
            var existing = await FindDraftAsync(entity.id);

            var productNames = await EnsureReferencesExistAsync(entity, existing.VendorId);

            existing.VendorId = entity.VendorId;
            existing.SourceType = entity.SourceType;
            existing.Reference = entity.Reference;
            existing.Note = entity.Note;
            if (entity.ReceivedAt != default)
                existing.ReceivedAt = entity.ReceivedAt;

            // Always update the receipt row, even when only lines changed, so its concurrency token is checked.
            existing.ModifiedAt = DateTime.UtcNow;

            SyncLines(entity.Lines, existing);

            await _context.SaveChangesAsync();

            // Return the saved state (server-set fields and line ids included) to the caller.
            entity.Number = existing.Number;
            entity.Status = existing.Status;
            entity.ReceivedAt = existing.ReceivedAt;
            entity.CreatedByUserId = existing.CreatedByUserId;
            entity.PostedByUserId = existing.PostedByUserId;
            entity.PostedAt = existing.PostedAt;
            entity.Vendor = null;
            entity.Lines = existing.Lines;
            entity.intConcurrencyId = existing.intConcurrencyId;
            entity.CreateAt = existing.CreateAt;
            entity.ModifiedAt = existing.ModifiedAt;

            await FillNamesAsync(entity.Lines, productNames);
        }

        /// <summary>Deletes a Draft and its lines. 409 when the receipt is posted.</summary>
        public override async Task DeleteAsync(StockReceipt entity)
        {
            var existing = await FindDraftAsync(entity.id);

            _dbSet.Remove(existing);
            await _context.SaveChangesAsync();
        }

        public async Task<StockReceipt> PostAsync(int id)
        {
            // Only reached through admin-only endpoints, so someone is always signed in.
            var userId = _currentUser.Id!.Value;

            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    await PostReceipt(id, userId);
                    break;
                }
                catch (Exception ex) when (attempt < MaxPostAttempts && IsRetryable(ex))
                {
                    // Another writer changed one of the same balances: everything was rolled back, start over.
                    _context.ChangeTracker.Clear();
                }
            }

            return (await GetByIdAsync(id))!;
        }

        public async Task<StockReceipt> UnpostAsync(int id)
        {
            var userId = _currentUser.Id!.Value;

            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    await UnpostReceipt(id, userId);
                    break;
                }
                catch (Exception ex) when (attempt < MaxPostAttempts && IsRetryable(ex))
                {
                    _context.ChangeTracker.Clear();
                }
            }

            return (await GetByIdAsync(id))!;
        }

        private async Task UnpostReceipt(int id, int userId)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();

            // Claim the receipt the same way posting does, so a double click reverses stock once.
            var claimed = await _dbSet
                .Where(r => r.id == id && r.Status == ReceiptStatus.Posted)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.Status, ReceiptStatus.Draft)
                    .SetProperty(r => r.intConcurrencyId, r => (int?)((r.intConcurrencyId ?? 0) + 1)));

            if (claimed == 0)
            {
                var exists = await _dbSet.AnyAsync(r => r.id == id);
                throw exists
                    ? new ConflictException("Only a posted receipt can be unposted.").WithKey("receipts.not_posted")
                    : NotFoundException.ForEntity(nameof(StockReceipt));
            }

            var receipt = await _dbSet
                .Include(r => r.Lines)
                .Include(r => r.Vendor)
                .FirstAsync(r => r.id == id);

            receipt.PostedAt = null;
            receipt.PostedByUserId = null;

            var stocks = await LockStocksAsync(receipt.Lines.Select(l => l.ProductId));
            var note = "Unposted " + MovementNote(receipt);

            foreach (var line in receipt.Lines.OrderBy(l => l.ProductId).ThenBy(l => l.ProductAttributeId).ThenBy(l => l.ProductAttributeValueId))
            {
                // Leaving the method here rolls everything back (the transaction is never committed).
                if (!stocks.TryGetValue((line.ProductId, line.ProductAttributeId, line.ProductAttributeValueId), out var stock)
                    || !StockMath.TryReverseReceipt(stock, line.QtyReceived, line.QtyDamaged, line.UnitCost))
                    throw new ConflictException("These units are no longer in stock, so the receipt cannot be unposted.").WithKey("receipts.cannot_unpost");

                _context.StockMovements.Add(new StockMovement
                {
                    ProductId = line.ProductId,
                    ProductAttributeId = line.ProductAttributeId,
                    ProductAttributeValueId = line.ProductAttributeValueId,
                    Reason = StockMovementReason.Unposted,
                    AvailableChange = -(line.QtyReceived - line.QtyDamaged),
                    DamagedChange = -line.QtyDamaged,
                    AvailableAfter = stock.QtyAvailable,
                    DamagedAfter = stock.QtyDamaged,
                    StockReceiptId = receipt.id,
                    Note = note.Length > 500 ? note[..500] : note,
                    UserId = userId
                });
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }

        private async Task PostReceipt(int id, int userId)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();

            // Claim the receipt. Only one request can turn a Draft into Posted, so a double click or a second tab
            // changes stock once; the row stays locked until this transaction ends.
            var claimed = await _dbSet
                .Where(r => r.id == id && r.Status == ReceiptStatus.Draft && r.Lines.Any())
                .ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.Status, ReceiptStatus.Posted)
                    .SetProperty(r => r.intConcurrencyId, r => (int?)((r.intConcurrencyId ?? 0) + 1)));

            if (claimed == 0)
                throw await NotPostableAsync(id);

            var receipt = await _dbSet
                .Include(r => r.Lines)
                .Include(r => r.Vendor)
                .FirstAsync(r => r.id == id);

            receipt.PostedAt = DateTime.UtcNow;
            receipt.PostedByUserId = userId;

            var stocks = await LockStocksAsync(receipt.Lines.Select(l => l.ProductId));

            var note = MovementNote(receipt);

            foreach (var line in receipt.Lines.OrderBy(l => l.ProductId).ThenBy(l => l.ProductAttributeId).ThenBy(l => l.ProductAttributeValueId))
            {
                var key = (line.ProductId, line.ProductAttributeId, line.ProductAttributeValueId);

                if (!stocks.TryGetValue(key, out var stock))
                {
                    stock = new ProductStock { ProductId = line.ProductId, ProductAttributeId = line.ProductAttributeId, ProductAttributeValueId = line.ProductAttributeValueId };
                    _context.ProductStocks.Add(stock);
                    stocks[key] = stock;
                }

                StockMath.ApplyReceipt(stock, line.QtyReceived, line.QtyDamaged, line.UnitCost);

                _context.StockMovements.Add(new StockMovement
                {
                    ProductId = line.ProductId,
                    ProductAttributeId = line.ProductAttributeId,
                    ProductAttributeValueId = line.ProductAttributeValueId,
                    Reason = StockMovementReason.Received,
                    AvailableChange = line.QtyReceived - line.QtyDamaged,
                    DamagedChange = line.QtyDamaged,
                    AvailableAfter = stock.QtyAvailable,
                    DamagedAfter = stock.QtyDamaged,
                    StockReceiptId = receipt.id,
                    Note = note,
                    UserId = userId
                });
            }

            // One save: balances, movements, the receipt's Posted* fields and their audit rows, in this transaction.
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }

        /// <summary>
        /// Loads the balances of these products, locked until the transaction ends. Concurrent posts touching the same
        /// product wait for each other instead of failing on the concurrency token; HOLDLOCK also locks a missing row's
        /// key, so two posts can't both create a product's first balance row. One query, in ProductId order.
        /// </summary>
        private async Task<Dictionary<(int ProductId, int? ProductAttributeId, int? ProductAttributeValueId), ProductStock>> LockStocksAsync(IEnumerable<int> productIds)
        {
            var ids = productIds.Distinct().OrderBy(id => id).Cast<object>().ToArray();
            var placeholders = string.Join(", ", ids.Select((_, i) => $"{{{i}}}"));

            // Not composed with LINQ operators: the hints must stay on the table read itself.
            return await _context.ProductStocks
                .FromSqlRaw($"SELECT * FROM [ProductStocks] WITH (UPDLOCK, HOLDLOCK) WHERE [ProductId] IN ({placeholders})", ids)
                .ToDictionaryAsync(s => (s.ProductId, s.ProductAttributeId, s.ProductAttributeValueId));
        }

        /// <summary>Why a receipt could not be claimed for posting.</summary>
        private async Task<AppException> NotPostableAsync(int id)
        {
            var state = await _dbSet
                .Where(r => r.id == id)
                .Select(r => new { r.Status, HasLines = r.Lines.Any() })
                .FirstOrDefaultAsync();

            if (state == null)
                return NotFoundException.ForEntity(nameof(StockReceipt));

            if (state.Status != ReceiptStatus.Draft)
                return new ConflictException("The receipt has already been posted.").WithKey("receipts.already_posted");

            return new BusinessRuleException("A receipt needs at least one line to be posted.").WithKey("receipts.empty");
        }

        /// <summary>
        /// Loads a receipt (tracked, with its lines) that is still a Draft, or throws 404 / 409.
        /// A post landing between this read and the save is caught by the concurrency token: posting bumps
        /// intConcurrencyId, so the save's UPDATE / DELETE of the receipt row matches nothing (409).
        /// </summary>
        private async Task<StockReceipt> FindDraftAsync(int id)
        {
            var receipt = await _dbSet
                .Include(r => r.Lines)
                .FirstOrDefaultAsync(r => r.id == id)
                ?? throw NotFoundException.ForEntity(nameof(StockReceipt));

            if (receipt.Status != ReceiptStatus.Draft)
                throw new ConflictException("Only a draft receipt can be changed or deleted.").WithKey("receipts.not_draft");

            return receipt;
        }

        /// <summary>
        /// The vendor must exist and be active (keeping the vendor a draft already had is allowed even if it was
        /// deactivated since), and every product must exist. 422 otherwise. Returns the products' names by id.
        /// </summary>
        private async Task<Dictionary<int, string>> EnsureReferencesExistAsync(StockReceipt receipt, int? currentVendorId)
        {
            var errors = new Dictionary<string, string[]>();

            if (receipt.VendorId is int vendorId)
            {
                var vendor = await _context.Vendors
                    .Where(v => v.id == vendorId)
                    .Select(v => new { v.IsActive })
                    .FirstOrDefaultAsync();

                if (vendor == null)
                    errors[nameof(StockReceipt.VendorId)] = new[] { "The vendor does not exist." };
                else if (!vendor.IsActive && vendorId != currentVendorId)
                    errors[nameof(StockReceipt.VendorId)] = new[] { "The vendor is inactive and cannot be picked." };
            }

            var productIds = receipt.Lines.Select(l => l.ProductId).Distinct().ToList();
            var names = await _context.Products
                .Where(p => productIds.Contains(p.id))
                .ToDictionaryAsync(p => p.id, p => p.Name);
            var missing = productIds.Except(names.Keys).ToList();

            if (missing.Count > 0)
                errors[nameof(StockReceipt.Lines)] = new[] { $"Product(s) not found: {string.Join(", ", missing)}." };
            else if (await VariantErrorsAsync(receipt.Lines) is { } variantErrors)
                errors[nameof(StockReceipt.Lines)] = variantErrors;

            if (errors.Count > 0)
                throw new BusinessRuleException("The receipt refers to records that do not exist or cannot be used.", errors)
                    .WithKey("receipts.invalid_references");

            return names;
        }

        /// <summary>PUT semantics for lines: a line not sent is removed. Lines are matched by product and variant (unique per receipt).</summary>
        private void SyncLines(List<StockReceiptItem> incoming, StockReceipt receipt)
        {
            var kept = new List<StockReceiptItem>();

            foreach (var source in incoming)
            {
                var target = receipt.Lines.FirstOrDefault(l => !kept.Contains(l) && l.ProductId == source.ProductId && l.ProductAttributeId == source.ProductAttributeId && l.ProductAttributeValueId == source.ProductAttributeValueId);

                if (target == null)
                {
                    target = new StockReceiptItem { ProductId = source.ProductId, ProductAttributeId = source.ProductAttributeId, ProductAttributeValueId = source.ProductAttributeValueId };
                    receipt.Lines.Add(target);
                }

                target.QtyReceived = source.QtyReceived;
                target.QtyDamaged = source.QtyDamaged;
                target.UnitCost = source.UnitCost;

                kept.Add(target);
            }

            foreach (var removed in receipt.Lines.Except(kept).ToList())
            {
                receipt.Lines.Remove(removed);
                _context.Remove(removed);
            }
        }

        /// <summary>"RCV-000123" from the ReceiptNumbers sequence (gaps are possible, duplicates are not).</summary>
        private async Task<string> NextNumberAsync()
        {
            // Not composed into a larger query: SQL Server does not allow NEXT VALUE FOR in a subquery.
            var values = await _context.Database
                .SqlQueryRaw<long>($"SELECT NEXT VALUE FOR [{I25DbContext.ReceiptNumberSequence}] AS [Value]")
                .ToListAsync();

            return $"RCV-{values[0]:D6}";
        }

        private static string? MovementNote(StockReceipt receipt)
        {
            var parts = new[] { receipt.Number, receipt.Vendor?.Name, receipt.Reference }
                .Where(p => !string.IsNullOrWhiteSpace(p));
            var note = string.Join(" · ", parts);

            return note.Length > 500 ? note[..500] : note;
        }

        private async Task FillNamesAsync(IEnumerable<StockReceiptItem> lines, Dictionary<int, string> names)
        {
            var list = lines.ToList();
            var variants = await VariantNames.LoadAsync(_context, list.Select(l => (l.ProductAttributeId, l.ProductAttributeValueId)));

            foreach (var line in list)
            {
                line.ProductName = names.GetValueOrDefault(line.ProductId);
                line.VariantName = variants.GetValueOrDefault((line.ProductAttributeId, line.ProductAttributeValueId));
            }
        }

        /// <summary>
        /// A line names its variant by the product's options in order: ProductAttributeId = a value of the first option
        /// (Red), ProductAttributeValueId = a value of the second (SM). A product with one option has no second value;
        /// a product with no options has neither. Returns the problems, or null when all lines are fine.
        /// </summary>
        private async Task<string[]?> VariantErrorsAsync(IEnumerable<StockReceiptItem> lines)
        {
            var list = lines.ToList();
            var productIds = list.Select(l => l.ProductId).Distinct().ToList();

            var attributes = await _context.ProductAttributes
                .AsNoTracking()
                .Where(a => productIds.Contains(a.ProductId) && a.Values.Any())
                .Select(a => new { a.ProductId, a.DisplayOrder, a.id, ValueIds = a.Values.Select(v => v.id).ToList() })
                .ToListAsync();

            var errors = new List<string>();

            foreach (var line in list)
            {
                var options = attributes.Where(a => a.ProductId == line.ProductId).OrderBy(a => a.DisplayOrder).ThenBy(a => a.id).ToList();

                if (options.Count > 2)
                    errors.Add($"Product {line.ProductId} has more than two options, which receiving by variant does not support.");
                else if (options.Count == 0 && (line.ProductAttributeId.HasValue || line.ProductAttributeValueId.HasValue))
                    errors.Add($"Product {line.ProductId} has no options, so it has no variants.");
                else if (options.Count > 0 && !line.ProductAttributeId.HasValue)
                    errors.Add($"Product {line.ProductId} has options: choose a variant.");
                else if (options.Count > 0 && !options[0].ValueIds.Contains(line.ProductAttributeId!.Value))
                    errors.Add($"Product {line.ProductId}: ProductAttributeId is not a value of its first option.");
                else if (options.Count == 1 && line.ProductAttributeValueId.HasValue)
                    errors.Add($"Product {line.ProductId} has one option, so ProductAttributeValueId must be empty.");
                else if (options.Count == 2 && (!line.ProductAttributeValueId.HasValue || !options[1].ValueIds.Contains(line.ProductAttributeValueId.Value)))
                    errors.Add($"Product {line.ProductId}: ProductAttributeValueId must be a value of its second option.");
            }

            return errors.Count == 0 ? null : errors.ToArray();
        }

        /// <summary>Today in the server's time zone (the date the person receiving the goods sees).</summary>
        private static DateOnly Today() => DateOnly.FromDateTime(DateTime.Now);

        private static bool IsRetryable(Exception ex) => ex switch
        {
            DbUpdateConcurrencyException => true,
            DbUpdateException { InnerException: SqlException sql } => IsRetryableSql(sql),
            SqlException sql => IsRetryableSql(sql),
            _ => false
        };

        private static bool IsRetryableSql(SqlException sql) =>
            sql.Number is Deadlock or UniqueIndexViolation or UniqueConstraintViolation;
    }
}
