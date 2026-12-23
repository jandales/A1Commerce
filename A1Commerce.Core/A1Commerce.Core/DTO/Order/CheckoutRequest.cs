using A1Commerce.Core.Enums;

namespace A1Commerce.Core.DTO
{
    public class CheckoutRequest
    {
        public int CustomerId { get; set; }
        public OrderAddressDto Address { get; set; } = new();
        public int ShippingMethodId { get; set; }
        public PaymentMethod? PaymentMethod { get; set; }
        public string? CouponCode { get; set; }
        public List<OrderLineDto> Lines { get; set; } = new();
    }
}
