using A1Commerce.Core.Enums;

namespace A1Commerce.Core.DTO
{
    public class WebsiteOrderRequest
    {
        public int CustomerId { get; set; }
        public OrderAddressDto Address { get; set; } = new();
        public List<WebsiteOrderLineDto> Lines { get; set; } = new();
        public int ShippingMethodId { get; set; }
        public string? CouponCode { get; set; }
        public PaymentMethod PaymentMethod { get; set; }
    }
}
