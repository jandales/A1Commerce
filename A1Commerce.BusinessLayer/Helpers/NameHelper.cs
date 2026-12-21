namespace A1Commerce.BusinessLayer.Helpers
{
    public static class NameHelper
    {
        public static string ShortName(string name)
        {
            var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            if (parts.Length == 0)
                return "Customer";

            if (parts.Length == 1)
                return parts[0];

            return $"{parts[0]} {char.ToUpperInvariant(parts[^1][0])}.";
        }
    }
}
