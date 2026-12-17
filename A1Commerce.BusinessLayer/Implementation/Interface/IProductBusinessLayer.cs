using A1Commerce.Core.Entities;

namespace A1Commerce.BusinessLayer.Implementation
{
    public interface IProductBusinessLayer : IBusinessLayer<Product>
    {
        Task<ProductImage> AddImageAsync(int productId, string path, string? altText);

        Task<ProductAttributeValue> SetAttributeValueImageAsync(int productId, int valueId, string? imagePath);
    }
}
