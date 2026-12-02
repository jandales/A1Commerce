using A1Commerce.Core.DTO;

namespace A1Commerce.BusinessLayer.Implementation
{
    public interface IGeneralSettingService
    {
        Task<GeneralSettingsDto> SaveAsync(GeneralSettingsDto request);
    }
}
