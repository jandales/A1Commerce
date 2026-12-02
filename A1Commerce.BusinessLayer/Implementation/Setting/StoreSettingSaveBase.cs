using A1Commerce.BusinessLayer.Implementation.Base;
using A1Commerce.BusinessLayer.Implementation.Interface;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Exceptions;
using A1Commerce.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace A1Commerce.BusinessLayer.Implementation
{
    public abstract class StoreSettingSaveBase
    {
        private readonly I25DbContext _db;
        private readonly IMemoryCache _cache;

        protected StoreSettingSaveBase(IRepository repository, IMemoryCache cache)
        {
            _db = repository.Context;
            _cache = cache;
        }

        protected async Task<StoreSetting> SaveAsync(int? token, Action<StoreSetting> apply)
        {
            var row = await _db.StoreSettings.FirstOrDefaultAsync(s => s.id == 1) ?? throw NotFoundException.ForEntity(nameof(StoreSetting));

            if (token != row.intConcurrencyId)
                throw Stale();

            _db.Entry(row).Property(r => r.intConcurrencyId).OriginalValue = token;
            apply(row);
            row.ModifiedAt = DateTime.UtcNow;

            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                throw Stale();
            }

            _cache.Remove(StoreSettingsReader.CacheKey);

            return row;
        }

        protected static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private static ConflictException Stale() =>
            (ConflictException)new ConflictException("Someone else changed these settings. Reload and try again.").WithKey("settings.stale");
    }
}
