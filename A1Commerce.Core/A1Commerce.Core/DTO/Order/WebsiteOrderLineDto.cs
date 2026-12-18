namespace A1Commerce.Core.DTO
{
    public class WebsiteOrderLineDto
    {
        public int ProductId { get; set; }
        public List<int> ValueIds { get; set; } = new();
        public int Quantity { get; set; }
    }
}
