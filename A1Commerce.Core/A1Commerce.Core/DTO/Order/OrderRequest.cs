using A1Commerce.Core.Enums;

namespace A1Commerce.Core.DTO
{
    public class OrderRequest
    {
        public int? CustomerId { get; set; }
        public OrderAddressDto Address { get; set; } = new();
        public List<OrderLineDto> Lines { get; set; } = new();
        public int ShippingMethodId { get; set; }
        public string? CouponCode { get; set; }
        public PaymentMethod? PaymentMethod { get; set; }

        public OrderChannel? Channel { get; set; }
        public PaymentStatus? PaymentStatus { get; set; }
        public string? PaymentReference { get; set; }
        public decimal? ShippingCharge { get; set; }
        public DiscountType? DiscountType { get; set; }
        public decimal DiscountValue { get; set; }
        public DateTime? OrderDate { get; set; }
        public string? Note { get; set; }
    }
}
