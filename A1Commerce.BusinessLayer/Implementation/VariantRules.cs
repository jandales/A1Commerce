using A1Commerce.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation
{
    internal static class VariantRules
    {
        public static async Task<string[]?> ErrorsAsync(I25DbContext context, IEnumerable<(int ProductId, int? First, int? Second)> lines)
        {
            var list = lines.ToList();
            var productIds = list.Select(l => l.ProductId).Distinct().ToList();

            var attributes = await context.ProductAttributes
                .AsNoTracking()
                .Where(a => productIds.Contains(a.ProductId) && a.Values.Any())
                .Select(a => new { a.ProductId, a.DisplayOrder, a.id, ValueIds = a.Values.Select(v => v.id).ToList() })
                .ToListAsync();

            var errors = new List<string>();

            foreach (var line in list)
            {
                var options = attributes.Where(a => a.ProductId == line.ProductId).OrderBy(a => a.DisplayOrder).ThenBy(a => a.id).ToList();

                if (options.Count > 2)
                    errors.Add($"Product {line.ProductId} has more than two options, which variants do not support.");
                else if (options.Count == 0 && (line.First.HasValue || line.Second.HasValue))
                    errors.Add($"Product {line.ProductId} has no options, so it has no variants.");
                else if (options.Count > 0 && !line.First.HasValue)
                    errors.Add($"Product {line.ProductId} has options: choose a variant.");
                else if (options.Count > 0 && !options[0].ValueIds.Contains(line.First!.Value))
                    errors.Add($"Product {line.ProductId}: ProductAttributeId is not a value of its first option.");
                else if (options.Count == 1 && line.Second.HasValue)
                    errors.Add($"Product {line.ProductId} has one option, so ProductAttributeValueId must be empty.");
                else if (options.Count == 2 && (!line.Second.HasValue || !options[1].ValueIds.Contains(line.Second.Value)))
                    errors.Add($"Product {line.ProductId}: ProductAttributeValueId must be a value of its second option.");
            }

            return errors.Count == 0 ? null : errors.ToArray();
        }
    }
}
