namespace A1Commerce.Core.DTO
{
    public class ReportPaymentsDto
    {
        public List<ReportGroupRowDto> Rows { get; set; } = new();
        public ReportCodSplitDto Cod { get; set; } = new();
    }
}
