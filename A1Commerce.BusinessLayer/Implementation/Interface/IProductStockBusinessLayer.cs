using A1Commerce.Core.Entities;

namespace A1Commerce.BusinessLayer.Implementation
{
    public interface IProductStockBusinessLayer : IBusinessLayer<ProductStock>
    {
        /// <summary>
        /// The product's stock balance (all its variants added up). A product that has never been received has no row yet:
        /// zeros and an unknown cost are returned. 404 when the product does not exist.
        /// </summary>
        Task<ProductStock> GetByProductIdAsync(int productId);

        /// <summary>The product's balance row for each variant that has been received, with the variant's name. Empty when never received. 404 when the product does not exist.</summary>
        Task<List<ProductStock>> GetVariantsAsync(int productId);
    }
}
