namespace A1Commerce.BusinessLayer.Implementation
{
    public sealed class PreparedOrderLine
    {
        public int ProductId { get; set; }
        public int? ProductAttributeId { get; set; }
        public int? ProductAttributeValueId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string? VariantName { get; set; }
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal LineTotal { get; set; }
    }
}
