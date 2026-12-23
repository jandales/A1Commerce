using A1Commerce.Core.Enums;

namespace A1Commerce.Core.DTO
{
    public class PaymentResult
    {
        public int PaymentId { get; set; }
        public int OrderId { get; set; }
        public PaymentMethod PaymentMethod { get; set; }
        public PaymentProviderType Provider { get; set; }
        public PaymentStatus Status { get; set; }
        public string? PaymentUrl { get; set; }
        public string? ProviderPaymentId { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}
