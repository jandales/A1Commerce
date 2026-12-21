using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation
{
    public sealed record CouponLine(int ProductId, decimal LineTotal);

    public sealed class CouponResult
    {
        public bool Valid { get; init; }
        public string? Message { get; init; }
        public int CouponId { get; init; }
        public string Code { get; init; } = string.Empty;
        public decimal Discount { get; init; }

        public static CouponResult Fail(string message)
        {
            return new CouponResult { Message = message };
        }
    }

    public static class CouponRules
    {
        public static string Normalize(string? code)
        {
            return (code ?? string.Empty).Trim().ToUpperInvariant();
        }

        public static async Task<CouponResult> EvaluateAsync(I25DbContext context, string? code, int? customerId, IReadOnlyCollection<CouponLine> lines)
        {
            var normalized = Normalize(code);

            if (normalized.Length == 0)
                return CouponResult.Fail("Enter a coupon code.");

            var coupon = await context.Coupons.AsNoTracking().Include(c => c.Products).FirstOrDefaultAsync(c => c.Code == normalized);

            if (coupon == null)
                return CouponResult.Fail("Coupon not found.");

            var now = DateTime.UtcNow;

            if (!coupon.IsActive)
                return CouponResult.Fail("This coupon is not active.");

            if (coupon.StartsAt > now)
                return CouponResult.Fail("This coupon is not valid yet.");

            if (coupon.ExpiresAt < now)
                return CouponResult.Fail("This coupon has expired.");

            if (coupon.UsageLimit > 0 && coupon.UsageCount >= coupon.UsageLimit)
                return CouponResult.Fail("This coupon has reached its usage limit.");

            if (customerId is int cid && coupon.PerCustomerLimit > 0)
            {
                var used = await context.CouponUsages.CountAsync(u => u.CouponId == coupon.id && u.CustomerId == cid && !u.IsCancelled);

                if (used >= coupon.PerCustomerLimit)
                    return CouponResult.Fail("This coupon has already been used the most times allowed for this account.");
            }

            var include = coupon.Products.Where(p => !p.Exclude).Select(p => p.ProductId).ToHashSet();
            var exclude = coupon.Products.Where(p => p.Exclude).Select(p => p.ProductId).ToHashSet();

            var eligible = lines.Where(l => (include.Count == 0 || include.Contains(l.ProductId)) && !exclude.Contains(l.ProductId)).ToList();

            if (eligible.Count == 0)
                return CouponResult.Fail("This coupon does not apply to any item in the order.");

            var eligibleSubtotal = eligible.Sum(l => l.LineTotal);

            if (eligibleSubtotal < coupon.MinSpend)
                return CouponResult.Fail($"Spend at least {coupon.MinSpend:0.##} on eligible items to use this coupon.");

            var discount = OrderMath.Discount(coupon.Type == CouponType.Percent ? DiscountType.Percent : DiscountType.Amount, coupon.Amount, eligibleSubtotal);

            if (coupon.MaxDiscount > 0)
                discount = Math.Min(discount, coupon.MaxDiscount);

            return new CouponResult { Valid = true, CouponId = coupon.id, Code = coupon.Code, Discount = discount };
        }
    }
}
