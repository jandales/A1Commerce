namespace A1Commerce.Core.DTO
{
    public class ReportCategoryRowDto
    {
        public string Name { get; set; } = string.Empty;
        public int Products { get; set; }
        public int Units { get; set; }
        public decimal ItemSales { get; set; }
        public decimal? Margin { get; set; }
        public decimal Share { get; set; }
    }
}
