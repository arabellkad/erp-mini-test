using System.Text.RegularExpressions;
using ErpMini.Accounting.Domain.Accounts;
using ErpMini.SharedKernel;

namespace ErpMini.Accounting.Domain.Journal;

/// <summary>A document type a fiscal year starts with; the country pack lists them.</summary>
public sealed record NumberSeriesDefinition(string DocumentType, LocalizedText Names);

/// <summary>
/// Číselný rad: numbers documents of one type within a fiscal year, e.g. ID2600001. Numbers are
/// assigned when a document is posted and only ever increase, whatever the document's date: the
/// next number can be raised but never set to or below <see cref="LastNumber"/>, so no document is
/// numbered into a gap. Once a number is used, the format (prefix, padding) is fixed.
/// </summary>
public sealed partial class NumberSeries : Entity, ITenantOwned
{
    /// <summary>Document types of year closing; every country pack defines series for them.</summary>
    public const string ClosingDocumentType = "UZ";
    public const string OpeningDocumentType = "OT";

    private NumberSeries() { }

    public Guid CompanyId { get; private init; }
    public Guid FiscalYearId { get; private init; }
    public string DocumentType { get; private init; } = "";
    public LocalizedText Names { get; private set; } = new();
    public string Prefix { get; private set; } = "";
    public int NextNumber { get; private set; } = 1;
    public int Padding { get; private set; } = 5;

    /// <summary>The highest number this series has given to a document; 0 when none yet.</summary>
    public int LastNumber { get; private set; }

    /// <summary>Optimistic concurrency token (PostgreSQL xmin), so two posts never take the same number.</summary>
    public uint Version { get; private set; }

    public static NumberSeries Create(
        Guid companyId, Guid fiscalYearId, string documentType, LocalizedText names, string prefix, int padding = 5)
    {
        Guard.Against(!CodePattern().IsMatch(documentType), AccountingErrors.NumberSeries.InvalidCode);
        Guard.Against(!IsValidPrefix(prefix), AccountingErrors.NumberSeries.InvalidPrefix);
        return new NumberSeries
        {
            CompanyId = companyId,
            FiscalYearId = fiscalYearId,
            DocumentType = documentType,
            Names = names,
            Prefix = prefix,
            Padding = Math.Clamp(padding, 1, 10),
        };
    }

    public void Update(LocalizedText names, string prefix, int nextNumber, int padding)
    {
        padding = Math.Clamp(padding, 1, 10);
        Guard.Against(!IsValidPrefix(prefix), AccountingErrors.NumberSeries.InvalidPrefix);
        Guard.Against(nextNumber < 1 || nextNumber <= LastNumber, AccountingErrors.NumberSeries.NumberAlreadyUsed,
            new Dictionary<string, object?> { ["lastNumber"] = LastNumber });
        Guard.Against(LastNumber > 0 && (prefix != Prefix || padding != Padding), AccountingErrors.NumberSeries.FormatLocked);

        Names = names;
        Prefix = prefix;
        NextNumber = nextNumber;
        Padding = padding;
    }

    /// <summary>A prefix is 1 to 20 characters without whitespace (it starts every document number).</summary>
    public static bool IsValidPrefix(string? prefix) =>
        !string.IsNullOrEmpty(prefix) && prefix.Length <= 20 && !prefix.Any(char.IsWhiteSpace);

    /// <summary>
    /// Whether two prefixes can produce the same document number: one is the other followed only by
    /// digits (e.g. <c>DF</c> and <c>DF2</c>: DF2600001 is both DF + 2600001 and DF2 + 600001).
    /// </summary>
    public static bool PrefixesOverlap(string a, string b)
    {
        var (shorter, longer) = a.Length <= b.Length ? (a, b) : (b, a);
        return longer.StartsWith(shorter, StringComparison.Ordinal) && longer[shorter.Length..].All(char.IsAsciiDigit);
    }

    /// <summary>Gives the next number to a document being posted.</summary>
    public string Take()
    {
        LastNumber = NextNumber++;
        return $"{Prefix}{LastNumber.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(Padding, '0')}";
    }

    [GeneratedRegex("^[A-Z0-9]{1,10}$")]
    private static partial Regex CodePattern();
}
