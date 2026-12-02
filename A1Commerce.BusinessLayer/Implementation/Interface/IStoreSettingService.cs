using A1Commerce.Core.DTO;

namespace A1Commerce.BusinessLayer.Implementation
{
    public interface IStoreSettingService
    {
        Task<StoreSettingsDto> GetAsync();

        Task<SettingOptionsDto> OptionsAsync();

        Task<PublicSettingsDto> PublicAsync();
    }
}
