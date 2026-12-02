using A1Commerce.Core.Entities;
using A1Commerce.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation
{
    internal static class StockLocks
    {
        public static async Task<Dictionary<(int ProductId, int? ProductAttributeId, int? ProductAttributeValueId), ProductStock>> LoadAsync(I25DbContext context, IEnumerable<int> productIds)
        {
            var ids = productIds.Distinct().OrderBy(id => id).Cast<object>().ToArray();
            var placeholders = string.Join(", ", ids.Select((_, i) => $"{{{i}}}"));

            return await context.ProductStocks
                .FromSqlRaw($"SELECT * FROM [ProductStocks] WITH (UPDLOCK, HOLDLOCK) WHERE [ProductId] IN ({placeholders})", ids)
                .ToDictionaryAsync(s => (s.ProductId, s.ProductAttributeId, s.ProductAttributeValueId));
        }
    }
}
