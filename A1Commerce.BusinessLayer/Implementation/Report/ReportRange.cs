using System.Globalization;
using A1Commerce.Core.DTO;

namespace A1Commerce.BusinessLayer.Implementation
{
    public sealed class ReportRange
    {
        public const int MaxYears = 5;
        public const string DefaultPreset = "30d";

        private static readonly string[] Presets = { "today", "yesterday", "7d", "30d", "this_month", "last_month", "this_year", "custom" };

        public DateOnly From { get; }
        public DateOnly To { get; }
        public string Preset { get; }
        public TimeZoneInfo Zone { get; }

        public ReportRange(DateOnly from, DateOnly to, string preset, TimeZoneInfo zone)
        {
            From = from;
            To = to;
            Preset = preset;
            Zone = zone;
        }

        public int Days => To.DayNumber - From.DayNumber + 1;

        public DateTime FromUtc => ToUtc(From);

        public DateTime ToUtcExclusive => ToUtc(To.AddDays(1));

        public string Bucket => Days <= 31 ? "day" : Days <= 186 ? "week" : "month";

        public string Slug => $"{From:yyyy-MM-dd}-to-{To:yyyy-MM-dd}";

        public ReportRange Previous()
        {
            var to = From.AddDays(-1);
            return new ReportRange(to.AddDays(-(Days - 1)), to, "custom", Zone);
        }

        public string Label
        {
            get
            {
                var c = CultureInfo.InvariantCulture;

                if (From == To)
                    return From.ToString("d MMM yyyy", c);

                return From.ToString(From.Year == To.Year ? "d MMM" : "d MMM yyyy", c) + " - " + To.ToString("d MMM yyyy", c);
            }
        }

        public ReportRangeDto ToDto() => new()
        {
            From = From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            To = To.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Label = Label,
            Bucket = Bucket,
            TimeZone = Zone.Id,
            Preset = Preset,
            Days = Days
        };

        public List<ReportBucket> Buckets()
        {
            var c = CultureInfo.InvariantCulture;
            var kind = Bucket;
            var list = new List<ReportBucket>();
            var cursor = From;

            while (cursor <= To)
            {
                var start = kind switch
                {
                    "week" => cursor.AddDays(-(((int)cursor.DayOfWeek + 6) % 7)),
                    "month" => new DateOnly(cursor.Year, cursor.Month, 1),
                    _ => cursor
                };
                var next = kind switch
                {
                    "week" => start.AddDays(7),
                    "month" => start.AddMonths(1),
                    _ => start.AddDays(1)
                };

                var label = kind switch
                {
                    "week" => "Week of " + start.ToString("d MMM", c),
                    "month" => start.ToString(From.Year == To.Year ? "MMM" : "MMM yyyy", c),
                    _ => start.ToString("d MMM", c)
                };
                var key = kind == "month" ? start.ToString("yyyy-MM", c) : start.ToString("yyyy-MM-dd", c);

                var clippedStart = start < From ? From : start;
                var clippedEnd = next > To.AddDays(1) ? To.AddDays(1) : next;

                list.Add(new ReportBucket(key, label, ToUtc(clippedStart), ToUtc(clippedEnd)));
                cursor = next;
            }

            return list;
        }

        public static TimeZoneInfo FindZone(string? id)
        {
            foreach (var candidate in new[] { id, "Asia/Manila", "Singapore Standard Time" })
            {
                if (string.IsNullOrWhiteSpace(candidate))
                    continue;

                try
                {
                    return TimeZoneInfo.FindSystemTimeZoneById(candidate);
                }
                catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
                {
                }
            }

            return TimeZoneInfo.Utc;
        }

        public static ReportRange Resolve(string? range, string? from, string? to, TimeZoneInfo zone, DateTime utcNow)
        {
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), zone));
            var preset = string.IsNullOrWhiteSpace(range) ? DefaultPreset : range.Trim().ToLowerInvariant();

            if (!Presets.Contains(preset))
                preset = DefaultPreset;

            if (preset == "custom")
            {
                if (!TryParse(from, out var start) || !TryParse(to, out var end))
                    return Named(DefaultPreset, today, zone);

                if (start > end)
                    (start, end) = (end, start);

                if (end > today)
                    end = today;

                if (start > end)
                    start = end;

                var earliest = end.AddYears(-MaxYears);
                if (start < earliest)
                    start = earliest;

                return new ReportRange(start, end, "custom", zone);
            }

            return Named(preset, today, zone);
        }

        private static ReportRange Named(string preset, DateOnly today, TimeZoneInfo zone)
        {
            switch (preset)
            {
                case "today":
                    return new ReportRange(today, today, preset, zone);
                case "yesterday":
                    return new ReportRange(today.AddDays(-1), today.AddDays(-1), preset, zone);
                case "7d":
                    return new ReportRange(today.AddDays(-6), today, preset, zone);
                case "this_month":
                    return new ReportRange(new DateOnly(today.Year, today.Month, 1), today, preset, zone);
                case "last_month":
                    var first = new DateOnly(today.Year, today.Month, 1).AddMonths(-1);
                    return new ReportRange(first, first.AddMonths(1).AddDays(-1), preset, zone);
                case "this_year":
                    return new ReportRange(new DateOnly(today.Year, 1, 1), today, preset, zone);
                default:
                    return new ReportRange(today.AddDays(-29), today, DefaultPreset, zone);
            }
        }

        private static bool TryParse(string? value, out DateOnly date) =>
            DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

        private DateTime ToUtc(DateOnly date)
        {
            var local = DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);

            if (Zone.IsInvalidTime(local))
                local = local.AddHours(1);

            return TimeZoneInfo.ConvertTimeToUtc(local, Zone);
        }
    }
}
