using A1Commerce.Core.DTO;
using A1Commerce.Core.Entities;

namespace A1Commerce.BusinessLayer.Implementation
{
    public interface IReviewBusinessLayer : IBusinessLayer<Review>
    {
        Task<Review> ToggleBlockAsync(int id);

        Task DeleteManyAsync(IReadOnlyCollection<int> ids);

        Task<Review> SubmitAsync(int customerId, int productId, int rating, string comment);

        Task<ReviewSummary> SummaryAsync(int productId);

        Task<StoreProductReviews> StoreListAsync(int productId, int? customerId);

        Task DeleteOwnAsync(int customerId, int productId);
    }
}
