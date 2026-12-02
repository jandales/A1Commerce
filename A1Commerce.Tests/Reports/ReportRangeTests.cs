using A1Commerce.BusinessLayer.Implementation;

namespace A1Commerce.Tests.Reports
{
    public class ReportRangeTests
    {
        private static readonly TimeZoneInfo Zone = ReportRange.FindZone("Asia/Manila");
        private static readonly DateTime Now = new(2026, 11, 18, 4, 0, 0, DateTimeKind.Utc);

        private static ReportRange Resolve(string? range, string? from = null, string? to = null) => ReportRange.Resolve(range, from, to, Zone, Now);

        [Theory]
        [InlineData("today", "2026-11-18", "2026-11-18")]
        [InlineData("yesterday", "2026-11-17", "2026-11-17")]
        [InlineData("7d", "2026-11-12", "2026-11-18")]
        [InlineData("30d", "2026-10-20", "2026-11-18")]
        [InlineData("this_month", "2026-11-01", "2026-11-18")]
        [InlineData("last_month", "2026-10-01", "2026-10-31")]
        [InlineData("this_year", "2026-01-01", "2026-11-18")]
        public void Presets_are_worked_out_in_the_store_time_zone(string preset, string from, string to)
        {
            var r = Resolve(preset);

            Assert.Equal(from, r.ToDto().From);
            Assert.Equal(to, r.ToDto().To);
            Assert.Equal(preset, r.Preset);
        }

        [Fact]
        public void Today_in_the_store_time_zone_can_differ_from_today_in_utc()
        {
            var lateUtc = new DateTime(2026, 11, 18, 17, 0, 0, DateTimeKind.Utc);

            var r = ReportRange.Resolve("today", null, null, Zone, lateUtc);

            Assert.Equal("2026-11-19", r.ToDto().From);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("nonsense")]
        public void Bad_input_falls_back_to_the_last_30_days(string? range)
        {
            var r = Resolve(range);

            Assert.Equal("30d", r.Preset);
            Assert.Equal(30, r.Days);
        }

        [Fact]
        public void A_custom_range_is_checked_and_clamped()
        {
            Assert.Equal("30d", Resolve("custom", "2026-13-40", "2026-11-01").Preset);
            Assert.Equal("30d", Resolve("custom", "2026-11-01", null).Preset);

            var swapped = Resolve("custom", "2026-11-10", "2026-11-01");
            Assert.Equal("2026-11-01", swapped.ToDto().From);
            Assert.Equal("2026-11-10", swapped.ToDto().To);

            var future = Resolve("custom", "2026-11-10", "2027-05-01");
            Assert.Equal("2026-11-18", future.ToDto().To);

            var allFuture = Resolve("custom", "2027-01-01", "2027-02-01");
            Assert.Equal("2026-11-18", allFuture.ToDto().From);
            Assert.Equal("2026-11-18", allFuture.ToDto().To);

            var tooLong = Resolve("custom", "2010-01-01", "2026-11-01");
            Assert.Equal("2021-11-01", tooLong.ToDto().From);
        }

        [Fact]
        public void The_previous_period_has_the_same_length_and_ends_the_day_before()
        {
            var r = Resolve("custom", "2026-11-01", "2026-11-10");
            var p = r.Previous();

            Assert.Equal(10, p.Days);
            Assert.Equal("2026-10-22", p.ToDto().From);
            Assert.Equal("2026-10-31", p.ToDto().To);
        }

        [Fact]
        public void Utc_bounds_are_half_open_and_shifted_by_the_zone()
        {
            var r = Resolve("custom", "2026-11-01", "2026-11-01");

            Assert.Equal(new DateTime(2026, 10, 31, 16, 0, 0, DateTimeKind.Utc).Ticks, r.FromUtc.Ticks);
            Assert.Equal(new DateTime(2026, 11, 1, 16, 0, 0, DateTimeKind.Utc).Ticks, r.ToUtcExclusive.Ticks);
        }

        [Theory]
        [InlineData("2025-03-01", "2025-03-31", "day")]
        [InlineData("2025-03-01", "2025-04-01", "week")]
        [InlineData("2025-01-01", "2025-07-05", "week")]
        [InlineData("2025-01-01", "2025-07-06", "month")]
        public void The_bucket_follows_the_length(string from, string to, string expected)
        {
            Assert.Equal(expected, Resolve("custom", from, to).Bucket);
        }

        [Fact]
        public void Buckets_cover_the_range_without_gaps_or_overlaps()
        {
            foreach (var (from, to) in new[] { ("2026-11-01", "2026-11-30"), ("2026-01-05", "2026-06-20"), ("2024-03-15", "2026-02-10") })
            {
                var r = Resolve("custom", from, to);
                var buckets = r.Buckets();

                Assert.Equal(r.FromUtc, buckets.First().FromUtc);
                Assert.Equal(r.ToUtcExclusive, buckets.Last().ToUtc);

                for (var i = 1; i < buckets.Count; i++)
                    Assert.Equal(buckets[i - 1].ToUtc, buckets[i].FromUtc);

                Assert.Equal(buckets.Count, buckets.Select(b => b.Key).Distinct().Count());
            }
        }

        [Fact]
        public void Weeks_start_on_monday()
        {
            var r = Resolve("custom", "2025-11-05", "2025-12-20");
            var first = r.Buckets().First();

            Assert.Equal("2025-11-03", first.Key);
            Assert.Equal("Week of 3 Nov", first.Label);
        }

        [Fact]
        public void An_unknown_time_zone_falls_back()
        {
            Assert.NotNull(ReportRange.FindZone("Not/AZone"));
            Assert.NotNull(ReportRange.FindZone(null));
        }
    }
}
