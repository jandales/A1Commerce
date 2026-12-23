using A1Commerce.BusinessLayer.Extensions;
using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.Auth;
using A1Commerce.BusinessLayer.Parameters;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation
{
    public class ProductBusinessLayer : BaseBusinessLayer<Product>, IProductBusinessLayer
    {
        public ProductBusinessLayer(IRepository db, ICurrentUser currentUser) : base(db, currentUser)
        {
        }

        public override async Task<GetResponse> GetAsync(GetRequest request)
        {
            IQueryable<Product> query = _dbSet
                .AsNoTracking()
                .AsSplitQuery()
                .Include(p => p.Category)
                .Include(p => p.Images.OrderBy(i => i.SortOrder).ThenBy(i => i.id))
                .Include(p => p.Attributes.OrderBy(a => a.DisplayOrder).ThenBy(a => a.id))
                    .ThenInclude(a => a.Attribute)
                .Include(p => p.Attributes)
                    .ThenInclude(a => a.Values.OrderBy(v => v.DisplayOrder).ThenBy(v => v.id));

            if (request?.Filters?.Any() == true)
                query = query.Filter(request.Filters);

            query = query.Where(p => p.IsActive);

            if (request?.Sorts?.Any() == true)
                query = query.Sort(request.Sorts);

            if (request?.IsPaged != true)
            {
                return new GetResponse
                {
                    Success = true,
                    Message = "Records retrieved successfully.",
                    MessageKey = "messages.retrieved_many",
                    Data = await query.ToListAsync()
                };
            }

            var page = request.ResolvedPage;
            var pageSize = request.ResolvedPageSize;
            var totalCount = await query.CountAsync();

            if (request.Sorts?.Any() != true)
                query = query.OrderBy(p => p.id);

            return new GetResponse
            {
                Success = true,
                Message = "Records retrieved successfully.",
                MessageKey = "messages.retrieved_many",
                Data = await query.Paginate(page, pageSize).ToListAsync(),
                Pagination = PaginationMeta.Create(page, pageSize, totalCount)
            };
        }

        public override async Task<Product?> GetByIdAsync(int id)
        {
            return await _dbSet
                .AsNoTracking()
                .AsSplitQuery()
                .Include(p => p.Images.OrderBy(i => i.SortOrder).ThenBy(i => i.id))
                .Include(p => p.Attributes.OrderBy(a => a.DisplayOrder).ThenBy(a => a.id))
                    .ThenInclude(a => a.Attribute)
                .Include(p => p.Attributes)
                    .ThenInclude(a => a.Values.OrderBy(v => v.DisplayOrder).ThenBy(v => v.id))
                .FirstOrDefaultAsync(p => p.id == id);
        }

        public override async Task AddAsync(Product entity)
        {
            await EnsureReferencesExistAsync(entity);

            foreach (var attribute in entity.Attributes)
            {
                attribute.id = 0;
                attribute.Attribute = null;
                foreach (var value in attribute.Values)
                    value.id = 0;
            }

            foreach (var image in entity.Images)
                image.id = 0;

            EnsureOnePrimary(entity.Images);

            await base.AddAsync(entity);
        }

        public override async Task UpdateSync(Product entity)
        {
            var existing = await _dbSet
                .AsSplitQuery()
                .Include(p => p.Images)
                .Include(p => p.Attributes).ThenInclude(a => a.Values)
                .FirstOrDefaultAsync(p => p.id == entity.id)
                ?? throw NotFoundException.ForEntity(nameof(Product));

            await EnsureReferencesExistAsync(entity);
            EnsureOnePrimary(entity.Images);

            await using var transaction = _context.Database.CurrentTransaction == null
                ? await _context.Database.BeginTransactionAsync()
                : null;

            var currentPrimary = existing.Images.FirstOrDefault(i => i.IsPrimary);
            var newPrimary = entity.Images.FirstOrDefault(i => i.IsPrimary);
            if (currentPrimary != null && (newPrimary == null || Match(existing.Images, newPrimary) != currentPrimary))
            {
                currentPrimary.IsPrimary = false;
                await _context.SaveChangesAsync();
            }

            SyncProduct(entity, existing);
            SyncAttributes(entity.Attributes, existing);
            SyncImages(entity.Images, existing);

            await EnsureNoVariantLosesAValueAsync();

            await _context.SaveChangesAsync();

            if (transaction != null)
                await transaction.CommitAsync();

            entity.Attributes = existing.Attributes;
            entity.Images = existing.Images;
            entity.intConcurrencyId = existing.intConcurrencyId;
            entity.CreateAt = existing.CreateAt;
            entity.ModifiedAt = existing.ModifiedAt;
        }

        /// <summary>An option or value that stock was received for (a stock row, ledger row or receipt line points at it) cannot be removed: 409.</summary>
        private async Task EnsureNoVariantLosesAValueAsync()
        {
            var removedValues = _context.ChangeTracker.Entries<ProductAttributeValue>().Where(e => e.State == EntityState.Deleted).Select(e => e.Entity.id).ToList();
            var removedAttributes = _context.ChangeTracker.Entries<ProductAttribute>().Where(e => e.State == EntityState.Deleted).Select(e => e.Entity.id).ToList();

            if (removedAttributes.Count > 0)
                removedValues.AddRange(await _context.ProductAttributeValues.Where(v => removedAttributes.Contains(v.ProductAttributeId)).Select(v => v.id).ToListAsync());

            if (removedValues.Count == 0)
                return;

            var inUse = await _context.ProductStocks.AnyAsync(s => removedValues.Contains(s.ProductAttributeId!.Value) || removedValues.Contains(s.ProductAttributeValueId!.Value))
                || await _context.StockMovements.AnyAsync(m => removedValues.Contains(m.ProductAttributeId!.Value) || removedValues.Contains(m.ProductAttributeValueId!.Value))
                || await _context.StockReceiptItems.AnyAsync(i => removedValues.Contains(i.ProductAttributeId!.Value) || removedValues.Contains(i.ProductAttributeValueId!.Value));

            if (inUse)
                throw new ConflictException("An option or value that stock was received for cannot be removed.").WithKey("products.option_in_use");
        }

        public async Task<ProductImage> AddImageAsync(int productId, string path, string? altText)
        {
            if (!await _dbSet.AnyAsync(p => p.id == productId))
                throw NotFoundException.ForEntity(nameof(Product));

            var images = _context.ProductImages.Where(i => i.ProductId == productId);
            var isFirst = !await images.AnyAsync();

            var image = new ProductImage
            {
                ProductId = productId,
                Path = path,
                AltText = altText,
                IsPrimary = isFirst,
                SortOrder = isFirst ? 0 : await images.MaxAsync(i => i.SortOrder) + 1
            };

            _context.ProductImages.Add(image);
            await _context.SaveChangesAsync();

            return image;
        }

        public async Task<ProductAttributeValue> SetAttributeValueImageAsync(int productId, int valueId, string? imagePath)
        {
            var value = await _context.ProductAttributeValues
                .FirstOrDefaultAsync(v => v.id == valueId && v.ProductAttribute!.ProductId == productId)
                ?? throw NotFoundException.ForEntity(nameof(ProductAttributeValue));

            value.ImagePath = imagePath;
            await _context.SaveChangesAsync();

            return value;
        }

        private async Task EnsureReferencesExistAsync(Product product)
        {
            var errors = new Dictionary<string, string[]>();

            if (!await _context.Categories.AnyAsync(c => c.id == product.CategoryId))
                errors[nameof(Product.CategoryId)] = new[] { "The category does not exist." };

            var attributeIds = product.Attributes.Select(a => a.AttributeId).Distinct().ToList();
            var found = await _context.Attributes
                .Where(a => attributeIds.Contains(a.id))
                .Select(a => a.id)
                .ToListAsync();
            var missing = attributeIds.Except(found).ToList();

            if (missing.Count > 0)
                errors[nameof(Product.Attributes)] = new[] { $"Attribute(s) not found: {string.Join(", ", missing)}." };

            if (errors.Count > 0)
                throw new BusinessRuleException("The product refers to records that do not exist.", errors);
        }

        private static void EnsureOnePrimary(List<ProductImage> images)
        {
            if (images.Count == 0 || images.Count(i => i.IsPrimary) == 1)
                return;

            foreach (var image in images)
                image.IsPrimary = false;

            images.OrderBy(i => i.SortOrder).First().IsPrimary = true;
        }

        private static void SyncProduct(Product from, Product to)
        {
            to.Name = from.Name;
            to.Slug = from.Slug;
            to.Brand = from.Brand;
            to.Description = from.Description;
            to.ShortDescription = from.ShortDescription;
            to.CategoryId = from.CategoryId;
            to.RegularPrice = from.RegularPrice;
            to.SalePrice = from.SalePrice;
            to.IsActive = from.IsActive;
            to.IsFeatured = from.IsFeatured;
        }

        private void SyncAttributes(List<ProductAttribute> incoming, Product product)
        {
            var kept = new List<ProductAttribute>();

            foreach (var source in incoming)
            {
                var target = (source.id > 0 ? product.Attributes.FirstOrDefault(a => a.id == source.id) : null)
                    ?? product.Attributes.FirstOrDefault(a => !kept.Contains(a) && a.AttributeId == source.AttributeId);

                if (target == null)
                {
                    target = new ProductAttribute();
                    product.Attributes.Add(target);
                }

                target.AttributeId = source.AttributeId;
                target.DisplayOrder = source.DisplayOrder;
                SyncValues(source.Values, target);

                kept.Add(target);
            }

            foreach (var removed in product.Attributes.Except(kept).ToList())
            {
                product.Attributes.Remove(removed);
                _context.Remove(removed);
            }
        }

        private void SyncValues(List<ProductAttributeValue> incoming, ProductAttribute attribute)
        {
            var kept = new List<ProductAttributeValue>();

            foreach (var source in incoming)
            {
                var target = (source.id > 0 ? attribute.Values.FirstOrDefault(v => v.id == source.id) : null)
                    ?? attribute.Values.FirstOrDefault(v => !kept.Contains(v) && SameText(v.Value, source.Value));

                if (target == null)
                {
                    target = new ProductAttributeValue();
                    attribute.Values.Add(target);
                }

                target.Value = source.Value;
                target.ImagePath = source.ImagePath;
                target.DisplayOrder = source.DisplayOrder;

                kept.Add(target);
            }

            foreach (var removed in attribute.Values.Except(kept).ToList())
            {
                attribute.Values.Remove(removed);
                _context.Remove(removed);
            }
        }

        private void SyncImages(List<ProductImage> incoming, Product product)
        {
            var kept = new List<ProductImage>();

            foreach (var source in incoming)
            {
                var target = Match(product.Images, source, kept);

                if (target == null)
                {
                    target = new ProductImage();
                    product.Images.Add(target);
                }

                target.Path = source.Path;
                target.AltText = source.AltText;
                target.IsPrimary = source.IsPrimary;
                target.SortOrder = source.SortOrder;

                kept.Add(target);
            }

            foreach (var removed in product.Images.Except(kept).ToList())
            {
                product.Images.Remove(removed);
                _context.Remove(removed);
            }
        }

        private static ProductImage? Match(List<ProductImage> existing, ProductImage source, List<ProductImage>? taken = null)
        {
            return (source.id > 0 ? existing.FirstOrDefault(i => i.id == source.id) : null)
                ?? existing.FirstOrDefault(i => (taken == null || !taken.Contains(i)) && SameText(i.Path, source.Path));
        }

        private static bool SameText(string? a, string? b) =>
            string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
