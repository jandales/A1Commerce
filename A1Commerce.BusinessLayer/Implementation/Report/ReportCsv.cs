using System.Globalization;
using System.Text;

namespace A1Commerce.BusinessLayer.Implementation
{
    public static class ReportCsv
    {
        public static byte[] Build(IEnumerable<IEnumerable<string?>> rows)
        {
            var text = new StringBuilder();

            foreach (var row in rows)
                text.Append(string.Join(",", row.Select(Cell))).Append("\r\n");

            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetPreamble().Concat(Encoding.UTF8.GetBytes(text.ToString())).ToArray();
        }

        public static string Cell(string? value)
        {
            var text = value ?? string.Empty;

            if (text.Length > 0 && (text[0] is '=' or '+' or '-' or '@' or '\t' or '\r'))
                text = "'" + text;

            return text.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0 ? "\"" + text.Replace("\"", "\"\"") + "\"" : text;
        }

        public static string Money(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

        public static string Money(decimal? value) => value.HasValue ? Money(value.Value) : string.Empty;

        public static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

        public static string Number(int? value) => value.HasValue ? Number(value.Value) : string.Empty;

        public static string Percent(decimal value) => value.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
