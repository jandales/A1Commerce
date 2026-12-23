using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.Auth;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation
{
    /// <summary>Reads stock balances. Balances are written only by stock operations such as posting a receipt.</summary>
    public class ProductStockBusinessLayer : BaseBusinessLayer<ProductStock>, IProductStockBusinessLayer
    {
        public ProductStockBusinessLayer(IRepository db, ICurrentUser currentUser) : base(db, currentUser)
        {
        }

        public async Task<ProductStock> GetByProductIdAsync(int productId)
        {
            var rows = await _dbSet.AsNoTracking().Where(s => s.ProductId == productId).ToListAsync();

            if (rows.Count == 1)
                return rows[0];

            if (rows.Count > 1)
                return Total(productId, rows);

            if (!await _context.Products.AnyAsync(p => p.id == productId))
                throw NotFoundException.ForEntity(nameof(Product));

            return new ProductStock { ProductId = productId };
        }

        public async Task<List<ProductStock>> GetVariantsAsync(int productId)
        {
            if (!await _context.Products.AnyAsync(p => p.id == productId))
                throw NotFoundException.ForEntity(nameof(Product));

            var rows = await _dbSet.AsNoTracking().Where(s => s.ProductId == productId).ToListAsync();
            var names = await VariantNames.LoadAsync(_context, rows.Select(r => (r.ProductAttributeId, r.ProductAttributeValueId)));

            foreach (var row in rows)
                row.VariantName = names.GetValueOrDefault((row.ProductAttributeId, row.ProductAttributeValueId));

            return rows.OrderBy(r => r.VariantName).ThenBy(r => r.id).ToList();
        }

        /// <summary>All variants added up; the cost is the average over the units on hand of the variants that have one.</summary>
        private static ProductStock Total(int productId, List<ProductStock> rows)
        {
            var priced = rows.Where(r => r.Cost.HasValue && r.QtyAvailable + r.QtyDamaged > 0).ToList();
            var units = priced.Sum(r => r.QtyAvailable + r.QtyDamaged);

            return new ProductStock
            {
                ProductId = productId,
                QtyAvailable = rows.Sum(r => r.QtyAvailable),
                QtyDamaged = rows.Sum(r => r.QtyDamaged),
                Cost = units > 0 ? Math.Round(priced.Sum(r => r.Cost!.Value * (r.QtyAvailable + r.QtyDamaged)) / units, 2, MidpointRounding.AwayFromZero) : null
            };
        }
    }
}
