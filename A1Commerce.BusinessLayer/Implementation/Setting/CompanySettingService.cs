using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.DTO;
using Microsoft.Extensions.Caching.Memory;

namespace A1Commerce.BusinessLayer.Implementation
{
    public class CompanySettingService : StoreSettingSaveBase, ICompanySettingService
    {
        public CompanySettingService(IRepository repository, IMemoryCache cache) : base(repository, cache)
        {
        }

        public async Task<CompanySettingsDto> SaveAsync(CompanySettingsDto request)
        {
            var row = await SaveAsync(request.IntConcurrencyId, r =>
            {
                r.CompanyName = Clean(request.CompanyName);
                r.CompanyAddress = Clean(request.CompanyAddress);
                r.CompanyCity = Clean(request.CompanyCity);
                r.CompanyRegion = Clean(request.CompanyRegion);
                r.CompanyCountry = Clean(request.CompanyCountry);
                r.CompanyPostalCode = Clean(request.CompanyPostalCode);
                r.CompanyPhone = Clean(request.CompanyPhone);
            });

            return SettingMapper.ToCompany(row);
        }
    }
}
