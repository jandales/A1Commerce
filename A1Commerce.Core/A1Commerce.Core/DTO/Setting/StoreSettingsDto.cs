namespace A1Commerce.Core.DTO
{
    public class StoreSettingsDto
    {
        public GeneralSettingsDto General { get; set; } = new();
        public CompanySettingsDto Company { get; set; } = new();
        public InventorySettingsDto Inventory { get; set; } = new();
        public PaymentSettingsDto Payments { get; set; } = new();
    }
}
