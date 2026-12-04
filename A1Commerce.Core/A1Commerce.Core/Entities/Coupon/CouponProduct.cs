using System.Text.Json.Serialization;

namespace A1Commerce.Core.Entities
{
    public class CouponProduct : BaseEntity
    {
        public int CouponId { get; set; }
        public int ProductId { get; set; }
        public bool Exclude { get; set; }

        [JsonIgnore]
        public Coupon? Coupon { get; set; }

        [JsonIgnore]
        public Product? Product { get; set; }
    }
}
