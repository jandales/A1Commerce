namespace A1Commerce.Core.DTO
{
    public class TopCustomerDto
    {
        public int CustomerId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Email { get; set; }
        public int Orders { get; set; }
        public decimal NetSales { get; set; }
    }
}
