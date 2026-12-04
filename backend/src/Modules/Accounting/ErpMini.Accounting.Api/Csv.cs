using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Http;

namespace ErpMini.Accounting.Api;

/// <summary>
/// CSV export for spreadsheets: semicolon separated, UTF-8 with BOM, numbers in the request culture,
/// so Excel opens it correctly with Slovak (or other) regional settings.
/// </summary>
internal static class Csv
{
    public static IResult File(string fileName, IEnumerable<string> header, IEnumerable<IEnumerable<object?>> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(';', header.Select(Escape)));
        foreach (var row in rows)
        {
            sb.AppendLine(string.Join(';', row.Select(Format)));
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return Results.File(bytes, "text/csv; charset=utf-8", fileName);
    }

    private static string Format(object? value) => value switch
    {
        null => "",
        decimal d => d.ToString("0.00", CultureInfo.CurrentCulture),
        DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        _ => Escape(Convert.ToString(value, CultureInfo.CurrentCulture) ?? ""),
    };

    private static string Escape(string value) =>
        value.IndexOfAny([';', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
}
