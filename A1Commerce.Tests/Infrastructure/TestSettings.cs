using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.DTO;

namespace A1Commerce.Tests.Infrastructure
{
    public sealed class TestSettings : IStoreSettings
    {
        private readonly StoreSettingsSnapshot _snapshot;

        public TestSettings(int lowStock = 5, string timeZone = "Asia/Manila")
        {
            _snapshot = new StoreSettingsSnapshot { LowStockThreshold = lowStock, TimeZone = timeZone };
        }

        public Task<StoreSettingsSnapshot> GetAsync() => Task.FromResult(_snapshot);
    }
}
