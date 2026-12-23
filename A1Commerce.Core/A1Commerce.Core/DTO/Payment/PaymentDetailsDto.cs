using A1Commerce.Core.Enums;

namespace A1Commerce.Core.DTO
{
    public class PaymentDetailsDto
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public PaymentMethod PaymentMethod { get; set; }
        public PaymentProviderType Provider { get; set; }
        public PaymentStatus Status { get; set; }
        public decimal Amount { get; set; }
        public decimal RefundedAmount { get; set; }
        public string Currency { get; set; } = string.Empty;
        public string? ProviderPaymentId { get; set; }
        public DateTime? PaidAt { get; set; }
        public DateTime? CreatedAt { get; set; }
        public List<PaymentTransactionDto> Transactions { get; set; } = new();
    }
}
