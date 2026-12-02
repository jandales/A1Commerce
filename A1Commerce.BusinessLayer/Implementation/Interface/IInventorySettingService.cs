using A1Commerce.Core.DTO;

namespace A1Commerce.BusinessLayer.Implementation
{
    public interface IInventorySettingService
    {
        Task<InventorySettingsDto> SaveAsync(InventorySettingsDto request);
    }
}
