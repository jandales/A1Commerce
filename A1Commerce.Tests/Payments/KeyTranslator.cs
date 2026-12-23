using A1Commerce.Core.Localization;

namespace A1Commerce.Tests.Payments
{
    public sealed class KeyTranslator : ITranslator
    {
        public string Locale { get; } = "en";

        public IReadOnlyCollection<string> AvailableLocales { get; } = new[] { "en" };

        public string Get(string key, object? replace = null, string? locale = null)
        {
            return key;
        }

        public string Choice(string key, int count, object? replace = null, string? locale = null)
        {
            return key;
        }

        public bool Has(string key, string? locale = null)
        {
            return true;
        }

        public IReadOnlyDictionary<string, string> All(string? locale = null, string? group = null)
        {
            return new Dictionary<string, string>();
        }
    }
}
