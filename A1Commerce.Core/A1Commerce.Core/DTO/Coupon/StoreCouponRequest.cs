namespace A1Commerce.Core.DTO
{
    public class StoreCouponRequest
    {
        public string? Code { get; set; }
        public List<WebsiteOrderLineDto> Lines { get; set; } = new();
    }
}
