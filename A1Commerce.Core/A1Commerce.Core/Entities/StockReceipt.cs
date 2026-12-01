using A1Commerce.Core.Enums;

namespace A1Commerce.Core.Entities
{
    public class StockReceipt : BaseEntity
    {
        public string Number { get; set; } = string.Empty;

        public int? VendorId { get; set; }

        public ReceiptSourceType SourceType { get; set; } = ReceiptSourceType.Direct;

        public string? Reference { get; set; }

        public ReceiptStatus Status { get; set; } = ReceiptStatus.Draft;

        public bool IsPosted => Status == ReceiptStatus.Posted;

        public DateOnly ReceivedAt { get; set; }

        public string? Note { get; set; }

        public int CreatedByUserId { get; set; }

        public int? PostedByUserId { get; set; }

        public DateTime? PostedAt { get; set; }

        public Vendor? Vendor { get; set; }

        public List<StockReceiptItem> Lines { get; set; } = new();
    }
}
