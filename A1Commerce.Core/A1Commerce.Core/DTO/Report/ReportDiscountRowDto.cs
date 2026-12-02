namespace A1Commerce.Core.DTO
{
    public class ReportDiscountRowDto
    {
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public int Uses { get; set; }
        public decimal Given { get; set; }
        public decimal NetSales { get; set; }
    }
}
