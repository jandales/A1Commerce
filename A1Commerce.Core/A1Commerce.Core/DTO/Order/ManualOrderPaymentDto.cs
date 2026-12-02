using A1Commerce.Core.Enums;

namespace A1Commerce.Core.DTO
{
    public class ManualOrderPaymentDto
    {
        public PaymentMethod Method { get; set; }
        public PaymentStatus Status { get; set; }
        public string? Reference { get; set; }
    }
}
