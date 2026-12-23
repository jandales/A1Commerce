using A1Commerce.Core.Enums;

namespace A1Commerce.Core.DTO
{
    public class PaymentTransactionDto
    {
        public int Id { get; set; }
        public PaymentTransactionType Type { get; set; }
        public PaymentTransactionStatus Status { get; set; }
        public string TransactionReference { get; set; } = string.Empty;
        public string? ProviderTransactionId { get; set; }
        public decimal Amount { get; set; }
        public string Currency { get; set; } = string.Empty;
        public string? ResponseCode { get; set; }
        public DateTime? CreatedAt { get; set; }
    }
}
