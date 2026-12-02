namespace A1Commerce.Core.DTO
{
    public class LowStockRowDto
    {
        public int ProductId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? VariantName { get; set; }
        public int QtyAvailable { get; set; }
        public int SoldInRange { get; set; }
    }
}
