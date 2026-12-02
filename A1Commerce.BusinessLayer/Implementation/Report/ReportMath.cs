namespace A1Commerce.BusinessLayer.Implementation
{
    public static class ReportMath
    {
        public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

        public static decimal Percent(decimal part, decimal whole) =>
            whole > 0 ? Math.Round(part / whole * 100m, 1, MidpointRounding.AwayFromZero) : 0m;

        public static decimal? Change(decimal current, decimal previous)
        {
            if (Math.Abs(previous) < 0.005m)
                return Math.Abs(current) < 0.005m ? 0m : null;

            return Math.Round((current - previous) / Math.Abs(previous) * 100m, 1, MidpointRounding.AwayFromZero);
        }
    }
}
