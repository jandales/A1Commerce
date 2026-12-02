namespace A1Commerce.Core.DTO
{
    public class ReportInventoryDto
    {
        public List<MovementRowDto> Movements { get; set; } = new();
        public decimal StockValue { get; set; }
        public int VariantsWithoutCost { get; set; }
        public int LowStockThreshold { get; set; }
        public List<LowStockRowDto> LowStock { get; set; } = new();
    }
}
