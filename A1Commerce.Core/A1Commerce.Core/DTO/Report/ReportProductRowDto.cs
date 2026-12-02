namespace A1Commerce.Core.DTO
{
    public class ReportProductRowDto
    {
        public int ProductId { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Units { get; set; }
        public decimal ItemSales { get; set; }
        public decimal? Margin { get; set; }
        public int? Stock { get; set; }
    }
}
