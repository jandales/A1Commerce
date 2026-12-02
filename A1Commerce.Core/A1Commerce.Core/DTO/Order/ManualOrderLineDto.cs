namespace A1Commerce.Core.DTO
{
    public class ManualOrderLineDto
    {
        public int ProductId { get; set; }
        public int? ProductAttributeId { get; set; }
        public int? ProductAttributeValueId { get; set; }
        public int Quantity { get; set; }
    }
}
