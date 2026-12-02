using A1Commerce.Core.DTO;
using A1Commerce.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation
{
    internal sealed class ProductQueries
    {
        private readonly I25DbContext _db;

        public ProductQueries(I25DbContext db)
        {
            _db = db;
        }

        public async Task<List<ReportProductRowDto>> ProductsAsync(ReportRange range)
        {
            var rows = await SalesQuery.Lines(_db, range)
                .GroupBy(i => i.ProductId)
                .Select(g => new
                {
                    ProductId = g.Key,
                    Name = g.Max(i => i.ProductName),
                    Units = g.Sum(i => i.Quantity),
                    Items = g.Sum(i => i.LineTotal),
                    Cost = g.Sum(i => i.UnitCost != null ? i.Quantity * i.UnitCost.Value : 0m),
                    Costed = g.Sum(i => i.UnitCost != null ? i.LineTotal : 0m)
                })
                .OrderByDescending(r => r.Items)
                .ThenBy(r => r.ProductId)
                .ToListAsync();

            var ids = rows.Select(r => r.ProductId).ToList();
            var stock = await _db.ProductStocks
                .Where(s => ids.Contains(s.ProductId))
                .GroupBy(s => s.ProductId)
                .Select(g => new { ProductId = g.Key, Qty = g.Sum(s => s.QtyAvailable) })
                .ToDictionaryAsync(x => x.ProductId, x => x.Qty);

            return rows.Select(r => new ReportProductRowDto
            {
                ProductId = r.ProductId,
                Name = r.Name ?? string.Empty,
                Units = r.Units,
                ItemSales = ReportMath.Round(r.Items),
                Margin = r.Costed > 0 ? ReportMath.Round(r.Costed - r.Cost) : null,
                Stock = stock.TryGetValue(r.ProductId, out var qty) ? qty : null
            }).ToList();
        }

        public async Task<List<ReportVariantRowDto>> VariantsAsync(ReportRange range, int productId)
        {
            var rows = await SalesQuery.Lines(_db, range)
                .Where(i => i.ProductId == productId)
                .GroupBy(i => new { i.ProductAttributeId, i.ProductAttributeValueId })
                .Select(g => new
                {
                    g.Key.ProductAttributeId,
                    g.Key.ProductAttributeValueId,
                    Name = g.Max(i => i.VariantName),
                    Units = g.Sum(i => i.Quantity),
                    Items = g.Sum(i => i.LineTotal)
                })
                .OrderByDescending(r => r.Units)
                .ToListAsync();

            var stock = await _db.ProductStocks
                .Where(s => s.ProductId == productId)
                .ToDictionaryAsync(s => (s.ProductAttributeId, s.ProductAttributeValueId), s => s.QtyAvailable);

            return rows.Select(r => new ReportVariantRowDto
            {
                ProductAttributeId = r.ProductAttributeId,
                ProductAttributeValueId = r.ProductAttributeValueId,
                Name = string.IsNullOrEmpty(r.Name) ? "No variant" : r.Name,
                Units = r.Units,
                ItemSales = ReportMath.Round(r.Items),
                Stock = stock.TryGetValue((r.ProductAttributeId, r.ProductAttributeValueId), out var qty) ? qty : null
            }).ToList();
        }

        public async Task<List<ReportCategoryRowDto>> CategoriesAsync(ReportRange range)
        {
            var rows = await SalesQuery.Lines(_db, range)
                .GroupBy(i => i.Product!.CategoryId)
                .Select(g => new
                {
                    CategoryId = g.Key,
                    Products = g.Select(i => i.ProductId).Distinct().Count(),
                    Units = g.Sum(i => i.Quantity),
                    Items = g.Sum(i => i.LineTotal),
                    Cost = g.Sum(i => i.UnitCost != null ? i.Quantity * i.UnitCost.Value : 0m),
                    Costed = g.Sum(i => i.UnitCost != null ? i.LineTotal : 0m)
                })
                .ToListAsync();

            var ids = rows.Select(r => r.CategoryId).ToList();
            var names = await _db.Categories.Where(c => ids.Contains(c.id)).ToDictionaryAsync(c => c.id, c => c.Name);
            var total = rows.Sum(r => r.Items);

            return rows
                .Select(r => new ReportCategoryRowDto
                {
                    Name = names.TryGetValue(r.CategoryId, out var name) ? name : "No category",
                    Products = r.Products,
                    Units = r.Units,
                    ItemSales = ReportMath.Round(r.Items),
                    Margin = r.Costed > 0 ? ReportMath.Round(r.Costed - r.Cost) : null,
                    Share = ReportMath.Percent(r.Items, total)
                })
                .OrderByDescending(r => r.ItemSales)
                .ThenBy(r => r.Name)
                .ToList();
        }
    }
}
