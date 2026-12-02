namespace A1Commerce.Core.DTO
{
    public class ReportResult<T>
    {
        public ReportRangeDto Range { get; set; } = new();
        public T Data { get; set; } = default!;
    }
}
