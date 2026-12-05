using System.Globalization;
using ErpMini.Accounting.Contracts;
using ErpMini.Accounting.Domain.Accounts;
using ErpMini.Accounting.Domain.FiscalYears;
using ErpMini.Accounting.Domain.Journal;
using ErpMini.Accounting.Domain.Templates;
using ErpMini.Accounting.Domain.Tax;

namespace ErpMini.Accounting.Application.Services;

internal static class Mapping
{
    /// <summary>Two-letter language of the request (set by request localization), e.g. <c>sk</c>.</summary>
    public static string Language => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

    public static string ToCamel(this Enum value)
    {
        var name = value.ToString();
        return char.ToLowerInvariant(name[0]) + name[1..];
    }

    public static LocalizedText ToLocalized(IReadOnlyDictionary<string, string> names) =>
        new(names
            .Where(kv => !string.IsNullOrWhiteSpace(kv.Value))
            .ToDictionary(kv => kv.Key.ToLowerInvariant(), kv => kv.Value.Trim()));

    public static FiscalYearDto ToDto(this FiscalYear year) => new(
        year.Id,
        year.Code,
        year.StartDate,
        year.EndDate,
        year.Status.ToCamel(),
        year.ClosedAt,
        year.Periods.Select(p => new AccountingPeriodDto(p.Number, p.StartDate, p.EndDate, p.Status.ToCamel())).ToList());

    public static AccountDto ToDto(this Account account, bool isPostable) => new(
        account.Id,
        account.Number,
        account.SyntheticNumber,
        account.AccountClass,
        account.Names.Get(Language),
        account.Names,
        account.Type.ToCamel(),
        account.IsSynthetic,
        account.TaxRelevant,
        account.IsActive,
        isPostable);

    public static NumberSeriesDto ToDto(this NumberSeries series) => new(
        series.Id,
        series.DocumentType,
        series.Names.Get(Language),
        series.Names,
        series.Prefix,
        series.NextNumber,
        series.LastNumber,
        series.Padding,
        $"{series.Prefix}{series.NextNumber.ToString(CultureInfo.InvariantCulture).PadLeft(series.Padding, '0')}");

    public static JournalEntryDto ToDto(this JournalEntry entry, IReadOnlyDictionary<Guid, string> accountNames) => new(
        entry.Id,
        entry.FiscalYearId,
        entry.DocumentType,
        entry.Number,
        entry.DocumentDate,
        entry.AccountingDate,
        entry.Description,
        entry.Status.ToCamel(),
        entry.Kind.ToCamel(),
        entry.ReversalOfId,
        entry.ReversedById,
        entry.ExternalReference,
        entry.TotalDebit,
        entry.TotalCredit,
        entry.CreatedBy,
        entry.CreatedAt,
        entry.PostedBy,
        entry.PostedAt,
        entry.Lines.Select(l => new JournalLineDto(
            l.Id, l.LineNo, l.AccountId, l.AccountNumber,
            accountNames.GetValueOrDefault(l.AccountId, ""), l.Debit, l.Credit, l.Text)).ToList());

    public static PostingTemplateDto ToDto(this PostingTemplate template, VatRateTable rates, DateOnly today) => new(
        template.Id,
        template.Code,
        template.Names.Get(Language),
        template.Names,
        template.Agenda.ToCamel(),
        template.DocumentType,
        template.Description,
        template.VatKind?.ToCamel(),
        template.VatRate,
        template.ReverseCharge,
        template.VatKind switch
        {
            null => null,
            VatRateKind.Custom => template.VatRate,
            { } kind => rates.ValidOn(today).FirstOrDefault(r => r.Kind == kind)?.Rate,
        },
        template.IsActive,
        template.Lines.Select(l => new PostingTemplateLineDto(
            l.LineNo, l.AccountNumber, l.Side.ToCamel(), l.Amount.ToCamel(), l.Text)).ToList());

    public static bool TryParseAccountType(string? value, out AccountType type) =>
        Enum.TryParse(value, ignoreCase: true, out type) && Enum.IsDefined(type);
}
