namespace A1Commerce.Core.DTO
{
    public class ReportVariantRowDto
    {
        public int? ProductAttributeId { get; set; }
        public int? ProductAttributeValueId { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Units { get; set; }
        public decimal ItemSales { get; set; }
        public int? Stock { get; set; }
    }
}
