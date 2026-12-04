using A1Commerce.Core.Enums;

namespace A1Commerce.Core.DTO
{
    public class ManualOrderRequest
    {
        public int? CustomerId { get; set; }
        public OrderAddressDto Address { get; set; } = new();
        public List<ManualOrderLineDto> Lines { get; set; } = new();
        public int ShippingMethodId { get; set; }
        public int? CourierId { get; set; }
        public string? CouponCode { get; set; }
        public decimal ShippingCharge { get; set; }
        public DiscountType? DiscountType { get; set; }
        public decimal DiscountValue { get; set; }
        public ManualOrderPaymentDto Payment { get; set; } = new();
        public OrderChannel Channel { get; set; }
        public DateTime? OrderDate { get; set; }
        public string? Note { get; set; }
    }
}
