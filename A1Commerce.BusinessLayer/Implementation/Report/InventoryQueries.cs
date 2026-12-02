using A1Commerce.Core.DTO;
using A1Commerce.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation
{
    internal sealed class InventoryQueries
    {
        private readonly I25DbContext _db;

        public InventoryQueries(I25DbContext db)
        {
            _db = db;
        }

        public async Task<ReportInventoryDto> InventoryAsync(ReportRange range, int threshold)
        {
            var from = range.FromUtc;
            var to = range.ToUtcExclusive;

            var movements = await _db.StockMovements
                .Where(m => m.CreateAt >= from && m.CreateAt < to)
                .GroupBy(m => m.Reason)
                .Select(g => new { Reason = g.Key, Movements = g.Count(), Units = g.Sum(m => m.AvailableChange < 0 ? -m.AvailableChange : m.AvailableChange) })
                .ToListAsync();

            var value = await _db.ProductStocks.Where(s => s.Cost != null).SumAsync(s => s.QtyAvailable * s.Cost!.Value);
            var withoutCost = await _db.ProductStocks.CountAsync(s => s.Cost == null && s.QtyAvailable > 0);

            var low = await _db.ProductStocks
                .Where(s => s.QtyAvailable <= threshold && s.Product!.IsActive)
                .OrderBy(s => s.QtyAvailable)
                .ThenBy(s => s.ProductId)
                .Take(50)
                .Select(s => new { s.ProductId, Name = s.Product!.Name, s.ProductAttributeId, s.ProductAttributeValueId, s.QtyAvailable })
                .ToListAsync();

            var productIds = low.Select(l => l.ProductId).Distinct().ToList();
            var sold = await SalesQuery.Lines(_db, range)
                .Where(i => productIds.Contains(i.ProductId))
                .GroupBy(i => new { i.ProductId, i.ProductAttributeId, i.ProductAttributeValueId })
                .Select(g => new { g.Key.ProductId, g.Key.ProductAttributeId, g.Key.ProductAttributeValueId, Units = g.Sum(i => i.Quantity) })
                .ToListAsync();

            var names = await VariantNames.LoadAsync(_db, low.Select(l => (l.ProductAttributeId, l.ProductAttributeValueId)));

            return new ReportInventoryDto
            {
                Movements = movements
                    .Select(m => new MovementRowDto { Reason = ReportLabels.Reason(m.Reason), Movements = m.Movements, Units = m.Units })
                    .OrderByDescending(m => m.Units)
                    .ToList(),
                StockValue = ReportMath.Round(value),
                VariantsWithoutCost = withoutCost,
                LowStockThreshold = threshold,
                LowStock = low.Select(l => new LowStockRowDto
                {
                    ProductId = l.ProductId,
                    Name = l.Name,
                    VariantName = names.GetValueOrDefault((l.ProductAttributeId, l.ProductAttributeValueId)),
                    QtyAvailable = l.QtyAvailable,
                    SoldInRange = sold
                        .Where(s => s.ProductId == l.ProductId && s.ProductAttributeId == l.ProductAttributeId && s.ProductAttributeValueId == l.ProductAttributeValueId)
                        .Sum(s => s.Units)
                }).ToList()
            };
        }
    }
}
