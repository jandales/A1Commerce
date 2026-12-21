namespace A1Commerce.Core.DTO
{
    public class CouponCheckResult
    {
        public bool Valid { get; set; }
        public string? Message { get; set; }
        public decimal Discount { get; set; }
        public string? Code { get; set; }
    }
}
