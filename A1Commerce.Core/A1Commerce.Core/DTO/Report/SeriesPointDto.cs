namespace A1Commerce.Core.DTO
{
    public class SeriesPointDto
    {
        public string Key { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public decimal NetSales { get; set; }
        public int Orders { get; set; }
    }
}
