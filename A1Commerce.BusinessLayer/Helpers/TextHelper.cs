namespace A1Commerce.BusinessLayer.Helpers
{
    public static class TextHelper
    {
        public static string? Clean(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
}
