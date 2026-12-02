using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.DTO;
using Microsoft.Extensions.Caching.Memory;

namespace A1Commerce.BusinessLayer.Implementation
{
    public class InventorySettingService : StoreSettingSaveBase, IInventorySettingService
    {
        public InventorySettingService(IRepository repository, IMemoryCache cache) : base(repository, cache)
        {
        }

        public async Task<InventorySettingsDto> SaveAsync(InventorySettingsDto request)
        {
            var row = await SaveAsync(request.IntConcurrencyId, r => r.LowStockThreshold = request.LowStockThreshold);

            return SettingMapper.ToInventory(row);
        }
    }
}
