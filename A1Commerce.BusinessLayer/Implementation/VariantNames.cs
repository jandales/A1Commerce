using A1Commerce.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation
{
    internal static class VariantNames
    {
        /// <summary>"Color: Red / Size: SM" for each (first value id, second value id) pair given. Pairs with no value are left out.</summary>
        public static async Task<Dictionary<(int? First, int? Second), string>> LoadAsync(I25DbContext context, IEnumerable<(int? First, int? Second)> pairs)
        {
            var wanted = pairs.Where(p => p.First.HasValue || p.Second.HasValue).Distinct().ToList();
            var result = new Dictionary<(int?, int?), string>();
            if (wanted.Count == 0)
                return result;

            var ids = wanted.SelectMany(p => new[] { p.First, p.Second }).Where(i => i.HasValue).Select(i => i!.Value).Distinct().ToList();
            var values = await context.ProductAttributeValues
                .AsNoTracking()
                .Where(v => ids.Contains(v.id))
                .Select(v => new { v.id, Label = v.ProductAttribute!.Attribute!.Name + ": " + v.Value })
                .ToDictionaryAsync(v => v.id, v => v.Label);

            foreach (var pair in wanted)
            {
                var parts = new[] { pair.First, pair.Second }.Where(i => i.HasValue && values.ContainsKey(i.Value)).Select(i => values[i!.Value]);
                result[pair] = string.Join(" / ", parts);
            }

            return result;
        }
    }
}
