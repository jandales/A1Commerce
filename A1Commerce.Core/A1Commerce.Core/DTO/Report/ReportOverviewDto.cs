namespace A1Commerce.Core.DTO
{
    public class ReportOverviewDto
    {
        public ReportRangeDto Range { get; set; } = new();
        public ReportRangeDto? Previous { get; set; }
        public ReportSummaryDto Summary { get; set; } = new();
        public ReportSummaryDto? PreviousSummary { get; set; }
        public Dictionary<string, decimal?> Changes { get; set; } = new();
        public List<SeriesPointDto> Series { get; set; } = new();
        public ReconciliationDto Reconciliation { get; set; } = new();
        public CodDueDto CodDueNow { get; set; } = new();
        public CodDueDto CodDueInRange { get; set; } = new();
    }
}
