using System.Globalization;
using A1Commerce.Core.DTO;

namespace A1Commerce.BusinessLayer.Implementation
{
    public static class SettingValues
    {
        public const string DefaultTimeZone = "Asia/Manila";

        private static readonly DateTime Sample = new(2026, 11, 2);

        public static readonly string[] DateFormats = { "d MMM yyyy", "MMM d, yyyy", "dd/MM/yyyy", "MM/dd/yyyy", "yyyy-MM-dd" };

        public static readonly string[] TimeFormats = { "12h", "24h" };

        public static readonly IReadOnlyList<CurrencyOptionDto> Currencies = new List<CurrencyOptionDto>
        {
            new() { Code = "USD", Symbol = "$", Name = "US dollar" },
            new() { Code = "PHP", Symbol = "₱", Name = "Philippine peso" },
            new() { Code = "EUR", Symbol = "€", Name = "Euro" },
            new() { Code = "GBP", Symbol = "£", Name = "Pound sterling" },
            new() { Code = "JPY", Symbol = "¥", Name = "Japanese yen" },
            new() { Code = "SGD", Symbol = "S$", Name = "Singapore dollar" },
            new() { Code = "AUD", Symbol = "A$", Name = "Australian dollar" },
            new() { Code = "CAD", Symbol = "C$", Name = "Canadian dollar" },
            new() { Code = "CNY", Symbol = "CN¥", Name = "Chinese yuan" },
            new() { Code = "INR", Symbol = "₹", Name = "Indian rupee" }
        };

        public static bool IsDateFormat(string? value) => value != null && DateFormats.Contains(value);

        public static bool IsTimeFormat(string? value) => value != null && TimeFormats.Contains(value);

        public static bool IsCurrency(string? value) => value != null && Currencies.Any(c => c.Code == value);

        public static bool IsTimeZone(string? id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return false;

            try
            {
                TimeZoneInfo.FindSystemTimeZoneById(id);
                return true;
            }
            catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
            {
                return false;
            }
        }

        public static List<SettingOptionDto> DateFormatOptions() =>
            DateFormats.Select(f => new SettingOptionDto { Value = f, Label = Sample.ToString(f, CultureInfo.InvariantCulture) }).ToList();

        public static List<SettingOptionDto> TimeFormatOptions() => new()
        {
            new SettingOptionDto { Value = "12h", Label = "1:30 PM" },
            new SettingOptionDto { Value = "24h", Label = "13:30" }
        };

        public static List<TimeZoneOptionDto> TimeZoneOptions(params string?[] alsoInclude)
        {
            var list = new Dictionary<string, TimeZoneOptionDto>();

            void Add(string id, TimeZoneInfo zone)
            {
                if (list.ContainsKey(id))
                    return;

                list[id] = new TimeZoneOptionDto { Id = id, Display = id.Replace('_', ' '), Offset = Offset(zone) };
            }

            foreach (var zone in TimeZoneInfo.GetSystemTimeZones())
            {
                var id = zone.Id;

                if (OperatingSystem.IsWindows() && TimeZoneInfo.TryConvertWindowsIdToIanaId(zone.Id, out var iana) && !string.IsNullOrEmpty(iana))
                    id = iana;

                Add(id, zone);
            }

            foreach (var extra in alsoInclude.Append(DefaultTimeZone))
            {
                if (string.IsNullOrWhiteSpace(extra) || list.ContainsKey(extra) || !IsTimeZone(extra))
                    continue;

                Add(extra, TimeZoneInfo.FindSystemTimeZoneById(extra));
            }

            return list.Values.OrderBy(z => TimeSpan.Parse(z.Offset.Replace("UTC", string.Empty).Replace("+", string.Empty))).ThenBy(z => z.Id).ToList();
        }

        private static string Offset(TimeZoneInfo zone)
        {
            var o = zone.BaseUtcOffset;
            return "UTC" + (o < TimeSpan.Zero ? "-" : "+") + Math.Abs(o.Hours).ToString("00") + ":" + Math.Abs(o.Minutes).ToString("00");
        }
    }
}
