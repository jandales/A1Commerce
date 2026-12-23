namespace A1Commerce.Core.DTO
{
    public class StoreCouponRequest
    {
        public string? Code { get; set; }
        public List<OrderLineDto> Lines { get; set; } = new();
    }
}
