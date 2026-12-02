using A1Commerce.Core.DTO;

namespace A1Commerce.BusinessLayer.Implementation
{
    public interface ICompanySettingService
    {
        Task<CompanySettingsDto> SaveAsync(CompanySettingsDto request);
    }
}
