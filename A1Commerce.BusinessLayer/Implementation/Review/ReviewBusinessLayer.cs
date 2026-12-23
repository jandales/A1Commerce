using A1Commerce.BusinessLayer.Helpers;
using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.Auth;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Enums;
using A1Commerce.Core.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Implementation
{
    public class ReviewBusinessLayer : BaseBusinessLayer<Review>, IReviewBusinessLayer
    {
        public ReviewBusinessLayer(IRepository db, ICurrentUser currentUser) : base(db, currentUser)
        {
        }

        protected override IQueryable<Review> ListQuery()
        {
            return _dbSet.AsNoTracking().Select(r => new Review
            {
                id = r.id,
                intConcurrencyId = r.intConcurrencyId,
                CreateAt = r.CreateAt,
                ModifiedAt = r.ModifiedAt,
                ProductId = r.ProductId,
                CustomerId = r.CustomerId,
                OrderId = r.OrderId,
                Rating = r.Rating,
                Comment = r.Comment,
                IsBlocked = r.IsBlocked,
                ProductName = r.Product!.Name,
                CustomerName = r.Customer!.Name,
            });
        }

        public override async Task<IEnumerable<Review>> GetAllAsync()
        {
            return await ListQuery().OrderByDescending(r => r.id).ToListAsync();
        }

        public override async Task<Review?> GetByIdAsync(int id)
        {
            return await ListQuery().FirstOrDefaultAsync(r => r.id == id);
        }

        public override Task AddAsync(Review entity)
        {
            throw new BusinessRuleException("Reviews are written by customers.");
        }

        public override Task UpdateSync(Review entity)
        {
            throw new BusinessRuleException("Reviews are written by customers.");
        }

        public async Task<Review> ToggleBlockAsync(int id)
        {
            var review = await _dbSet.FirstOrDefaultAsync(r => r.id == id) ?? throw NotFoundException.ForEntity(nameof(Review));

            review.IsBlocked = !review.IsBlocked;
            review.ModifiedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            return review;
        }

        public async Task DeleteManyAsync(IReadOnlyCollection<int> ids)
        {
            var reviews = await _dbSet.Where(r => ids.Contains(r.id)).ToListAsync();

            _dbSet.RemoveRange(reviews);
            await _context.SaveChangesAsync();
        }

        public async Task<Review> SubmitAsync(int customerId, int productId, int rating, string comment)
        {
            comment = (comment ?? string.Empty).Trim();

            if (rating < 1 || rating > 5)
                throw BusinessRuleException.ForField(nameof(Review.Rating), "Please select a rating from 1 to 5.");

            if (comment.Length == 0 || comment.Length > 1000)
                throw BusinessRuleException.ForField(nameof(Review.Comment), "Write a review of up to 1,000 characters.");

            if (!await _context.Products.AnyAsync(p => p.id == productId && p.IsActive))
                throw NotFoundException.ForEntity(nameof(Product));

            var orderId = await _context.Orders
                .Where(o => o.CustomerId == customerId && o.Status == OrderStatus.Delivered && o.Lines.Any(l => l.ProductId == productId))
                .OrderByDescending(o => o.OrderDate)
                .Select(o => (int?)o.id)
                .FirstOrDefaultAsync();

            var review = await _dbSet.FirstOrDefaultAsync(r => r.ProductId == productId && r.CustomerId == customerId);

            if (review == null)
            {
                review = new Review { ProductId = productId, CustomerId = customerId };
                _dbSet.Add(review);
            }
            else if (review.IsBlocked)
            {
                throw new BusinessRuleException("This review was hidden by the shop, so it cannot be changed.");
            }

            review.OrderId = orderId ?? review.OrderId;
            review.Rating = rating;
            review.Comment = comment;
            review.ModifiedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            return review;
        }

        public async Task<ReviewSummary> SummaryAsync(int productId)
        {
            var ratings = await _dbSet.AsNoTracking().Where(r => r.ProductId == productId && !r.IsBlocked).Select(r => r.Rating).ToListAsync();

            return new ReviewSummary { Count = ratings.Count, Average = ratings.Count == 0 ? 0 : Math.Round(ratings.Average(), 1) };
        }

        public async Task<StoreProductReviews> StoreListAsync(int productId, int? customerId)
        {
            if (!await _context.Products.AnyAsync(p => p.id == productId && p.IsActive))
                throw NotFoundException.ForEntity(nameof(Product));

            var rows = await _dbSet.AsNoTracking()
                .Where(r => r.ProductId == productId && (!r.IsBlocked || r.CustomerId == customerId))
                .OrderByDescending(r => r.CreateAt).ThenByDescending(r => r.id)
                .Select(r => new
                {
                    r.CustomerId,
                    Review = new StoreReview
                    {
                        Id = r.id,
                        Rating = r.Rating,
                        Comment = r.Comment,
                        Author = r.Customer!.Name,
                        Verified = r.OrderId != null,
                        IsBlocked = r.IsBlocked,
                        CreateAt = r.CreateAt,
                        ModifiedAt = r.ModifiedAt,
                    }
                })
                .ToListAsync();

            foreach (var row in rows)
                row.Review.Author = NameHelper.ShortName(row.Review.Author);

            var visible = rows.Where(r => !r.Review.IsBlocked).Select(r => r.Review).ToList();
            var breakdown = new int[5];
            foreach (var review in visible)
                breakdown[review.Rating - 1]++;

            return new StoreProductReviews
            {
                Summary = new ReviewSummary
                {
                    Count = visible.Count,
                    Average = visible.Count == 0 ? 0 : Math.Round(visible.Average(r => r.Rating), 1),
                },
                Breakdown = breakdown,
                Reviews = rows.Where(r => r.CustomerId != customerId).Select(r => r.Review).ToList(),
                Mine = rows.FirstOrDefault(r => r.CustomerId == customerId)?.Review,
            };
        }

        public async Task DeleteOwnAsync(int customerId, int productId)
        {
            var review = await _dbSet.FirstOrDefaultAsync(r => r.ProductId == productId && r.CustomerId == customerId)
                ?? throw NotFoundException.ForEntity(nameof(Review));

            _dbSet.Remove(review);
            await _context.SaveChangesAsync();
        }
    }
}
