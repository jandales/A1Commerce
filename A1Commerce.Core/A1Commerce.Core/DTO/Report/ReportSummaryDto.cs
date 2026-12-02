namespace A1Commerce.Core.DTO
{
    public class ReportSummaryDto
    {
        public int Orders { get; set; }
        public int Units { get; set; }
        public decimal ItemSales { get; set; }
        public decimal Discounts { get; set; }
        public decimal Shipping { get; set; }
        public decimal NetSales { get; set; }
        public decimal AverageOrderValue { get; set; }
        public decimal CostOfGoods { get; set; }
        public decimal? Margin { get; set; }
        public decimal CostCoverage { get; set; }
    }
}
