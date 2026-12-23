namespace A1Commerce.BusinessLayer.Implementation
{
    public sealed class PreparedOrder
    {
        public List<PreparedOrderLine> Lines { get; set; } = new();
        public decimal Subtotal { get; set; }
        public decimal Discount { get; set; }
        public decimal Gross { get; set; }
        public int? CouponId { get; set; }
        public string? CouponCode { get; set; }
        public DateTime OrderDate { get; set; }
    }
}
