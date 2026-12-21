namespace A1Commerce.BusinessLayer.Helpers
{
    public static class NameHelper
    {
        public static string ShortName(string name)
        {
            var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            return parts.Length switch
            {
                0 => "Customer",
                1 => parts[0],
                _ => $"{parts[0]} {char.ToUpperInvariant(parts[^1][0])}.",
            };
        }
    }
}
