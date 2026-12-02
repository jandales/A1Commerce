using A1Commerce.Core.DTO;

namespace A1Commerce.BusinessLayer.Implementation
{
    public interface IStoreSettings
    {
        Task<StoreSettingsSnapshot> GetAsync();
    }
}
