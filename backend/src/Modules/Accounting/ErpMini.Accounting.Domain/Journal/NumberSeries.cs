using System.Text.RegularExpressions;
using ErpMini.Accounting.Domain.Accounts;
using ErpMini.SharedKernel;

namespace ErpMini.Accounting.Domain.Journal;

/// <summary>Číselný rad: numbers documents of one type within a fiscal year, e.g. ID2600001.</summary>
public sealed partial class NumberSeries : Entity, ITenantOwned
{
    /// <summary>Document types every fiscal year starts with.</summary>
    public static readonly IReadOnlyList<(string Code, LocalizedText Names)> Defaults =
    [
        ("ID", new LocalizedText { ["sk"] = "Interný doklad", ["en"] = "Internal document" }),
        ("BV", new LocalizedText { ["sk"] = "Bankový výpis", ["en"] = "Bank statement" }),
        ("PD", new LocalizedText { ["sk"] = "Pokladničný doklad", ["en"] = "Cash voucher" }),
        ("OF", new LocalizedText { ["sk"] = "Odoslaná faktúra", ["en"] = "Issued invoice" }),
        ("DF", new LocalizedText { ["sk"] = "Došlá faktúra", ["en"] = "Received invoice" }),
        (ClosingDocumentType, new LocalizedText { ["sk"] = "Uzávierka", ["en"] = "Year closing" }),
        (OpeningDocumentType, new LocalizedText { ["sk"] = "Otvorenie účtov", ["en"] = "Opening of accounts" }),
    ];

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

    /// <summary>Optimistic concurrency token (PostgreSQL xmin), so two posts never take the same number.</summary>
    public uint Version { get; private set; }

    public static NumberSeries Create(
        Guid companyId, Guid fiscalYearId, string documentType, LocalizedText names, string prefix, int padding = 5)
    {
        Guard.Against(!CodePattern().IsMatch(documentType), AccountingErrors.NumberSeries.InvalidCode);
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
        Names = names;
        Prefix = prefix;
        NextNumber = Math.Max(1, nextNumber);
        Padding = Math.Clamp(padding, 1, 10);
    }

    public string Take() => $"{Prefix}{(NextNumber++).ToString().PadLeft(Padding, '0')}";

    [GeneratedRegex("^[A-Z0-9]{1,10}$")]
    private static partial Regex CodePattern();
}
