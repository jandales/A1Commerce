using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.DTO;
using Microsoft.Extensions.Caching.Memory;

namespace A1Commerce.BusinessLayer.Implementation
{
    public class GeneralSettingService : StoreSettingSaveBase, IGeneralSettingService
    {
        public GeneralSettingService(IRepository repository, IMemoryCache cache) : base(repository, cache)
        {
        }

        public async Task<GeneralSettingsDto> SaveAsync(GeneralSettingsDto request)
        {
            var row = await SaveAsync(request.IntConcurrencyId, r =>
            {
                r.StoreName = request.StoreName.Trim();
                r.Tagline = Clean(request.Tagline);
                r.StoreUrl = Clean(request.StoreUrl);
                r.StoreEmail = Clean(request.StoreEmail);
                r.TimeZone = request.TimeZone.Trim();
                r.DateFormat = request.DateFormat;
                r.TimeFormat = request.TimeFormat;
                r.CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant();
            });

            return SettingMapper.ToGeneral(row);
        }
    }
}
