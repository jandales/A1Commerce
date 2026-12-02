namespace A1Commerce.Core.DTO
{
    public class ReportRangeDto
    {
        public string From { get; set; } = string.Empty;
        public string To { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string Bucket { get; set; } = string.Empty;
        public string TimeZone { get; set; } = string.Empty;
        public string Preset { get; set; } = string.Empty;
        public int Days { get; set; }
    }
}
