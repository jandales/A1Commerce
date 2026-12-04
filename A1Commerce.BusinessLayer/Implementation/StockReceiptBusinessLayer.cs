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
    public class StockReceiptBusinessLayer : BaseBusinessLayer<StockReceipt>, IStockReceiptBusinessLayer
    {
        private const int Deadlock = 1205;
        private const int UniqueIndexViolation = 2601;
        private const int UniqueConstraintViolation = 2627;
        private const int MaxPostAttempts = 3;

        private readonly ICurrentUser _currentUser;

        public StockReceiptBusinessLayer(IRepository db, ICurrentUser currentUser) : base(db)
        {
            _currentUser = currentUser;
        }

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

        protected override IQueryable<StockReceipt> ListQuery() => _dbSet.AsNoTracking().Include(r => r.Vendor);

        public override async Task AddAsync(StockReceipt entity)
        {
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

            existing.ModifiedAt = DateTime.UtcNow;

            SyncLines(entity.Lines, existing);

            await _context.SaveChangesAsync();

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

        public override async Task DeleteAsync(StockReceipt entity)
        {
            var existing = await FindDraftAsync(entity.id);

            _dbSet.Remove(existing);
            await _context.SaveChangesAsync();
        }

        public async Task<StockReceipt> PostAsync(int id)
        {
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

            var receipt = await _dbSet
                .Include(r => r.Lines)
                .Include(r => r.Vendor)
                .FirstOrDefaultAsync(r => r.id == id) ?? throw NotFoundException.ForEntity(nameof(StockReceipt));

            if (receipt.Status != ReceiptStatus.Posted)
                throw new ConflictException("Only a posted receipt can be unposted.").WithKey("receipts.not_posted");

            receipt.Status = ReceiptStatus.Draft;
            receipt.PostedAt = null;
            receipt.PostedByUserId = null;

            var stocks = await LockStocksAsync(receipt.Lines.Select(l => l.ProductId));
            var note = "Unposted " + MovementNote(receipt);

            foreach (var line in receipt.Lines.OrderBy(l => l.ProductId).ThenBy(l => l.ProductAttributeId).ThenBy(l => l.ProductAttributeValueId))
            {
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

            var receipt = await _dbSet
                .Include(r => r.Lines)
                .Include(r => r.Vendor)
                .FirstOrDefaultAsync(r => r.id == id) ?? throw NotFoundException.ForEntity(nameof(StockReceipt));

            if (receipt.Status != ReceiptStatus.Draft)
                throw new ConflictException("The receipt has already been posted.").WithKey("receipts.already_posted");

            if (receipt.Lines.Count == 0)
                throw new BusinessRuleException("A receipt needs at least one line to be posted.").WithKey("receipts.empty");

            receipt.Status = ReceiptStatus.Posted;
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

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }

        private Task<Dictionary<(int ProductId, int? ProductAttributeId, int? ProductAttributeValueId), ProductStock>> LockStocksAsync(IEnumerable<int> productIds) =>
            StockLocks.LoadAsync(_context, productIds);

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

        private async Task<string> NextNumberAsync()
        {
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

        private Task<string[]?> VariantErrorsAsync(IEnumerable<StockReceiptItem> lines) =>
            VariantRules.ErrorsAsync(_context, lines.Select(l => (l.ProductId, l.ProductAttributeId, l.ProductAttributeValueId)));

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
