using A1Commerce.Core.Enums;

namespace A1Commerce.Core.DTO
{
    public class MarkOrderPaidRequest
    {
        public PaymentMethod Method { get; set; }
        public string? Reference { get; set; }
    }
}
