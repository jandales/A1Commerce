namespace A1Commerce.Core.DTO
{
    public class ReconciliationDto
    {
        public decimal ItemSales { get; set; }
        public decimal Discounts { get; set; }
        public decimal Shipping { get; set; }
        public decimal NetSales { get; set; }
    }
}
