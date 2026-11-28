using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation
{
    /// <summary>Reads stock balances. Balances are written only by stock operations such as posting a receipt.</summary>
    public class ProductStockBusinessLayer : BaseBusinessLayer<ProductStock>, IProductStockBusinessLayer
    {
        public ProductStockBusinessLayer(IRepository db) : base(db)
        {
        }

        public async Task<ProductStock> GetByProductIdAsync(int productId)
        {
            var stock = await _dbSet.AsNoTracking().FirstOrDefaultAsync(s => s.ProductId == productId);

            if (stock != null)
                return stock;

            if (!await _context.Products.AnyAsync(p => p.id == productId))
                throw NotFoundException.ForEntity(nameof(Product));

            return new ProductStock { ProductId = productId };
        }
    }
}
