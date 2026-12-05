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
    /// <summary>Column headers and file names per language; other languages fall back to English.</summary>
    private static readonly Dictionary<string, Dictionary<string, string>> Texts = new()
    {
        ["sk"] = new()
        {
            ["trialBalance"] = "obratova-predvaha", ["generalLedger"] = "hlavna-kniha", ["accountCard"] = "karta-uctu",
            ["journal"] = "dennik", ["account"] = "Účet", ["name"] = "Názov", ["accountName"] = "Názov účtu",
            ["openingDebit"] = "PS MD", ["openingCredit"] = "PS D", ["turnoverDebit"] = "Obraty MD", ["turnoverCredit"] = "Obraty D",
            ["closingDebit"] = "KS MD", ["closingCredit"] = "KS D", ["period"] = "Obdobie", ["debit"] = "MD", ["credit"] = "D",
            ["balance"] = "Zostatok", ["date"] = "Dátum", ["document"] = "Doklad", ["type"] = "Typ", ["description"] = "Popis",
            ["text"] = "Text", ["line"] = "Riadok",
        },
        ["en"] = new()
        {
            ["trialBalance"] = "trial-balance", ["generalLedger"] = "general-ledger", ["accountCard"] = "account-card",
            ["journal"] = "journal", ["account"] = "Account", ["name"] = "Name", ["accountName"] = "Account name",
            ["openingDebit"] = "Opening debit", ["openingCredit"] = "Opening credit", ["turnoverDebit"] = "Turnover debit",
            ["turnoverCredit"] = "Turnover credit", ["closingDebit"] = "Closing debit", ["closingCredit"] = "Closing credit",
            ["period"] = "Period", ["debit"] = "Debit", ["credit"] = "Credit", ["balance"] = "Balance", ["date"] = "Date",
            ["document"] = "Document", ["type"] = "Type", ["description"] = "Description", ["text"] = "Text", ["line"] = "Line",
        },
    };

    /// <summary>The text of <paramref name="key"/> in the request language.</summary>
    public static string T(string key) =>
        (Texts.GetValueOrDefault(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) ?? Texts["en"])
        .GetValueOrDefault(key) ?? Texts["en"][key];

    /// <summary>A file named by <paramref name="nameKey"/> (plus <paramref name="suffix"/>) with headers from <paramref name="headerKeys"/>.</summary>
    public static IResult File(string nameKey, string? suffix, IEnumerable<string> headerKeys, IEnumerable<IEnumerable<object?>> rows) =>
        File($"{T(nameKey)}{(suffix is null ? "" : "-" + suffix)}.csv", headerKeys.Select(T), rows);

    private static IResult File(string fileName, IEnumerable<string> header, IEnumerable<IEnumerable<object?>> rows)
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
