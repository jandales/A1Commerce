namespace A1Commerce.Core.DTO
{
    public class ReportQuery
    {
        public string? Range { get; set; }
        public string? From { get; set; }
        public string? To { get; set; }
        public bool Compare { get; set; } = true;
    }
}
