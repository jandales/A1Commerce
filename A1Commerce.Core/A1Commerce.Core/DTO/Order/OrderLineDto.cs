namespace A1Commerce.Core.DTO
{
    public class OrderLineDto
    {
        public int ProductId { get; set; }
        public int? ProductAttributeId { get; set; }
        public int? ProductAttributeValueId { get; set; }
        public List<int> ValueIds { get; set; } = new();
        public int Quantity { get; set; }
    }
}
