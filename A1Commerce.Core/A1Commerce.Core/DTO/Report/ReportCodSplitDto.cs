namespace A1Commerce.Core.DTO
{
    public class ReportCodSplitDto
    {
        public CountAmountDto Collected { get; set; } = new();
        public CountAmountDto DueShipped { get; set; } = new();
        public CountAmountDto DueNotShipped { get; set; } = new();
        public CountAmountDto Awaiting { get; set; } = new();
    }
}
