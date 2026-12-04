using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation
{
    public class CouponBusinessLayer : BaseBusinessLayer<Coupon>, ICouponBusinessLayer
    {
        public CouponBusinessLayer(IRepository db) : base(db)
        {
        }

        public override async Task<Coupon?> GetByIdAsync(int id) =>
            await _dbSet.AsNoTracking().Include(c => c.Products).FirstOrDefaultAsync(c => c.id == id);

        public override async Task AddAsync(Coupon entity)
        {
            entity.id = 0;
            entity.Code = CouponRules.Normalize(entity.Code);
            entity.UsageCount = 0;
            await EnsureProductsExistAsync(entity);

            foreach (var product in entity.Products)
            {
                product.id = 0;
                product.CouponId = 0;
            }

            await base.AddAsync(entity);
        }

        public override async Task UpdateSync(Coupon entity)
        {
            var existing = await _dbSet.Include(c => c.Products).FirstOrDefaultAsync(c => c.id == entity.id)
                ?? throw NotFoundException.ForEntity(nameof(Coupon));

            await EnsureProductsExistAsync(entity);

            existing.Code = CouponRules.Normalize(entity.Code);
            existing.Name = entity.Name;
            existing.Description = entity.Description;
            existing.Type = entity.Type;
            existing.Amount = entity.Amount;
            existing.MinSpend = entity.MinSpend;
            existing.MaxDiscount = entity.MaxDiscount;
            existing.UsageLimit = entity.UsageLimit;
            existing.PerCustomerLimit = entity.PerCustomerLimit;
            existing.StartsAt = entity.StartsAt;
            existing.ExpiresAt = entity.ExpiresAt;
            existing.IsActive = entity.IsActive;
            existing.ModifiedAt = DateTime.UtcNow;

            _context.CouponProducts.RemoveRange(existing.Products);
            existing.Products = entity.Products.Select(p => new CouponProduct { ProductId = p.ProductId, Exclude = p.Exclude }).ToList();

            await _context.SaveChangesAsync();

            entity.Products = existing.Products;
            entity.UsageCount = existing.UsageCount;
            entity.intConcurrencyId = existing.intConcurrencyId;
            entity.CreateAt = existing.CreateAt;
            entity.ModifiedAt = existing.ModifiedAt;
        }

        public override async Task DeleteAsync(Coupon entity)
        {
            if (await _context.CouponUsages.AnyAsync(u => u.CouponId == entity.id))
                throw new ConflictException("This coupon has been used on orders, so it cannot be deleted. Turn it off instead.").WithKey("coupons.in_use");

            var existing = await _dbSet.FirstOrDefaultAsync(c => c.id == entity.id);

            if (existing == null)
                return;

            _dbSet.Remove(existing);
            await _context.SaveChangesAsync();
        }

        public async Task<CouponCheckResult> CheckAsync(CouponCheckRequest request)
        {
            var ids = request.Lines.Select(l => l.ProductId).Distinct().ToList();
            var prices = await _context.Products
                .AsNoTracking()
                .Where(p => ids.Contains(p.id))
                .ToDictionaryAsync(p => p.id, p => p.SalePrice ?? p.RegularPrice);

            var lines = request.Lines
                .Where(l => prices.ContainsKey(l.ProductId))
                .Select(l => new CouponLine(l.ProductId, OrderMath.LineTotal(l.Quantity, OrderMath.Round(prices[l.ProductId]))))
                .ToList();

            var result = await CouponRules.EvaluateAsync(_context, request.Code, request.CustomerId, lines);

            return new CouponCheckResult { Valid = result.Valid, Message = result.Message, Discount = result.Discount, Code = result.Valid ? result.Code : null };
        }

        private async Task EnsureProductsExistAsync(Coupon entity)
        {
            var ids = entity.Products.Select(p => p.ProductId).Distinct().ToList();

            if (ids.Count != entity.Products.Count)
                throw new BusinessRuleException("A product is listed twice.", new Dictionary<string, string[]> { [nameof(Coupon.Products)] = new[] { "A product is listed twice." } }).WithKey("coupons.invalid_products");

            if (ids.Count > 0 && await _context.Products.CountAsync(p => ids.Contains(p.id)) != ids.Count)
                throw new BusinessRuleException("A product does not exist.", new Dictionary<string, string[]> { [nameof(Coupon.Products)] = new[] { "A product in the list does not exist." } }).WithKey("coupons.invalid_products");
        }
    }
}
