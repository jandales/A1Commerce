namespace A1Commerce.Core.DTO
{
    public class PaymentSettingsDto
    {
        public bool CashOnDeliveryEnabled { get; set; }
        public bool CashEnabled { get; set; }
        public bool BankTransferEnabled { get; set; }
        public bool GCashEnabled { get; set; }
        public bool MayaEnabled { get; set; }
        public bool OtherEnabled { get; set; }
        public int? IntConcurrencyId { get; set; }
    }
}
