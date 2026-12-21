using System.Text.Json.Serialization;
using A1Commerce.Core.Enums;

namespace A1Commerce.Core.Entities
{
    public class Order : BaseEntity
    {
        public string Number { get; set; } = string.Empty;

        public int? CustomerId { get; set; }

        public OrderChannel Channel { get; set; }

        public OrderStatus Status { get; set; }

        public DateTime OrderDate { get; set; }

        public int ShippingMethodId { get; set; }

        public decimal Subtotal { get; set; }

        public decimal ShippingCharge { get; set; }

        public DiscountType? DiscountType { get; set; }

        public decimal DiscountValue { get; set; }

        public decimal DiscountAmount { get; set; }

        public decimal GrossTotal { get; set; }

        public string? Note { get; set; }

        public int? CreatedByUserId { get; set; }

        public string? CreatedByName { get; set; }

        public DateTime? CancelledAt { get; set; }

        public int? CancelledByUserId { get; set; }

        public int? CourierId { get; set; }
        public int? CouponId { get; set; }
        public string? CouponCode { get; set; }

        public string? TrackingNumber { get; set; }

        public Courier? Courier { get; set; }

        public List<OrderItem> Lines { get; set; } = new();

        public OrderAddress? Address { get; set; }

        public OrderPayment? Payment { get; set; }

        [JsonIgnore]
        public Customer? Customer { get; set; }

        [JsonIgnore]
        public ShippingMethod? ShippingMethod { get; set; }
    }
}
