namespace A1Commerce.Core.DTO
{
    public class CouponCheckRequest
    {
        public string? Code { get; set; }
        public int? CustomerId { get; set; }
        public List<OrderLineDto> Lines { get; set; } = new();
    }
}
