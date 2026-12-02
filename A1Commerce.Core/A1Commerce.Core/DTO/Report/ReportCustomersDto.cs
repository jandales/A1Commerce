namespace A1Commerce.Core.DTO
{
    public class ReportCustomersDto
    {
        public int Customers { get; set; }
        public int New { get; set; }
        public int Returning { get; set; }
        public int Repeat { get; set; }
        public decimal RepeatRate { get; set; }
        public int GuestOrders { get; set; }
        public decimal GuestNetSales { get; set; }
        public List<TopCustomerDto> Top { get; set; } = new();
    }
}
