namespace A1Commerce.Core.DTO
{
    public class ReportGroupRowDto
    {
        public string Name { get; set; } = string.Empty;
        public int Orders { get; set; }
        public decimal NetSales { get; set; }
        public decimal AverageOrderValue { get; set; }
        public decimal Share { get; set; }
    }
}
