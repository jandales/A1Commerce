namespace A1Commerce.Core.DTO
{
    public class ReportFile
    {
        public string FileName { get; set; } = string.Empty;
        public byte[] Content { get; set; } = Array.Empty<byte>();
    }
}
