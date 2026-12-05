using System.Text.RegularExpressions;
using ErpMini.Accounting.Domain.Accounts;
using ErpMini.SharedKernel;

namespace ErpMini.Accounting.Domain.Templates;

/// <summary>
/// Where a posting template is offered. Features built on top of the journal (received and issued
/// invoices, bank statements, cash vouchers) list only the templates of their agenda.
/// </summary>
public enum TemplateAgenda
{
    /// <summary>Interné doklady and anything else entered directly in the journal.</summary>
    General = 0,

    /// <summary>Záväzky: došlé faktúry, nákupy.</summary>
    PurchaseInvoice = 1,

    /// <summary>Pohľadávky: odoslané faktúry, tržby.</summary>
    SalesInvoice = 2,

    /// <summary>Bankové výpisy.</summary>
    Bank = 3,

    /// <summary>Pokladničné doklady.</summary>
    Cash = 4,
}

public enum EntrySide
{
    /// <summary>Má dať (MD).</summary>
    Debit = 0,

    /// <summary>Dal (D).</summary>
    Credit = 1,
}

/// <summary>Which part of the document amount a template line takes.</summary>
public enum TemplateAmount
{
    /// <summary>Celková suma (with VAT).</summary>
    Total = 0,

    /// <summary>Základ dane (without VAT).</summary>
    Base = 1,

    /// <summary>DPH.</summary>
    Vat = 2,

    /// <summary>No amount; the user enters it.</summary>
    Manual = 3,
}

public sealed record PostingTemplateLineInput(string AccountNumber, EntrySide Side, TemplateAmount Amount, string? Text);

/// <summary>A line of an applied template; <see cref="Amount"/> is null for manual lines.</summary>
public sealed record AppliedTemplateLine(string AccountNumber, EntrySide Side, decimal? Amount, string? Text);

/// <summary>The result of applying a template to a document amount.</summary>
public sealed record AppliedTemplate(decimal? VatRate, decimal Base, decimal Vat, decimal Total, IReadOnlyList<AppliedTemplateLine> Lines);

/// <summary>
/// Predkontácia: a named, reusable posting pattern such as "nákup materiálu: 112 + 343 / 321".
/// Lines name accounts by number, so a template is valid across fiscal years. Applied to a
/// document amount it yields the journal lines, with the VAT split computed from <see cref="VatRate"/>.
/// </summary>
public sealed partial class PostingTemplate : AggregateRoot, ITenantOwned
{
    public const int MaxLines = 50;

    private readonly List<PostingTemplateLine> _lines = [];

    private PostingTemplate() { }

    public Guid CompanyId { get; private init; }
    public string Code { get; private set; } = "";
    public LocalizedText Names { get; private set; } = new();
    public TemplateAgenda Agenda { get; private set; }

    /// <summary>Document type (number series) the template is meant for, e.g. DF; null for any.</summary>
    public string? DocumentType { get; private set; }

    /// <summary>Default description (text) of the entry.</summary>
    public string? Description { get; private set; }

    /// <summary>VAT rate in percent; null when the template has no VAT lines.</summary>
    public decimal? VatRate { get; private set; }

    public bool IsActive { get; private set; } = true;
    public uint Version { get; private set; }

    public IReadOnlyList<PostingTemplateLine> Lines => _lines.OrderBy(l => l.LineNo).ToList();

    public static PostingTemplate Create(
        Guid companyId,
        string code,
        LocalizedText names,
        TemplateAgenda agenda,
        string? documentType,
        string? description,
        decimal? vatRate,
        IEnumerable<PostingTemplateLineInput> lines,
        bool isActive = true)
    {
        var template = new PostingTemplate { CompanyId = companyId };
        template.Update(code, names, agenda, documentType, description, vatRate, isActive, lines);
        return template;
    }

    public void Update(
        string code,
        LocalizedText names,
        TemplateAgenda agenda,
        string? documentType,
        string? description,
        decimal? vatRate,
        bool isActive,
        IEnumerable<PostingTemplateLineInput> lines)
    {
        code = code.Trim();
        Guard.Against(!CodePattern().IsMatch(code), AccountingErrors.Template.InvalidCode);
        Guard.Against(vatRate is { } rate && (rate < 0 || rate > 100 || decimal.Round(rate, 2) != rate),
            AccountingErrors.Template.InvalidVatRate);

        var input = lines.ToList();
        Guard.Against(input.Count is < 2 or > MaxLines
            || !input.Any(l => l.Side == EntrySide.Debit) || !input.Any(l => l.Side == EntrySide.Credit),
            AccountingErrors.Template.TooFewLines);
        Guard.Against(input.Any(l => !AccountNumberPattern().IsMatch(l.AccountNumber)), AccountingErrors.Account.InvalidNumber);
        Guard.Against(vatRate is null && input.Any(l => l.Amount is TemplateAmount.Base or TemplateAmount.Vat),
            AccountingErrors.Template.VatWithoutRate);
        Guard.Against(!IsBalanced(input), AccountingErrors.Template.Unbalanced);

        Code = code;
        Names = names;
        Agenda = agenda;
        DocumentType = string.IsNullOrWhiteSpace(documentType) ? null : documentType.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        VatRate = vatRate;
        IsActive = isActive;

        _lines.Clear();
        _lines.AddRange(input.Select((l, i) => new PostingTemplateLine(
            CompanyId, Id, i + 1, l.AccountNumber, l.Side, l.Amount, string.IsNullOrWhiteSpace(l.Text) ? null : l.Text.Trim())));
    }

    /// <summary>
    /// Journal lines for a document of <paramref name="amount"/>. The amount includes VAT when
    /// <paramref name="amountIncludesVat"/> is true (celková suma), else it is the base (základ).
    /// <paramref name="vatRate"/> overrides the template's rate for this document.
    /// Lines whose computed amount is zero (e.g. VAT at 0 %) are left out.
    /// </summary>
    public AppliedTemplate Apply(decimal amount, bool amountIncludesVat, decimal? vatRate = null)
    {
        Guard.Against(!IsActive, AccountingErrors.Template.Inactive);
        Guard.Against(amount == 0, AccountingErrors.Template.ZeroAmount);
        Guard.Against(decimal.Round(amount, 2) != amount, AccountingErrors.Entry.InvalidAmount);

        var rate = VatRate is null ? null : vatRate ?? VatRate;
        Guard.Against(rate is { } r && (r < 0 || r > 100), AccountingErrors.Template.InvalidVatRate);

        var (vatBase, vat, total) = SplitVat(amount, amountIncludesVat, rate ?? 0);
        var lines = Lines
            .Select(l => new AppliedTemplateLine(l.AccountNumber, l.Side, l.Amount switch
            {
                TemplateAmount.Total => total,
                TemplateAmount.Base => vatBase,
                TemplateAmount.Vat => vat,
                _ => null,
            }, l.Text))
            .Where(l => l.Amount is null || l.Amount != 0)
            .ToList();
        return new AppliedTemplate(rate, vatBase, vat, total, lines);
    }

    /// <summary>
    /// Splits a document amount into base, VAT and total, rounding VAT to cents (half away from zero).
    /// From a total the VAT is total × rate / (100 + rate); from a base it is base × rate / 100.
    /// </summary>
    public static (decimal Base, decimal Vat, decimal Total) SplitVat(decimal amount, bool amountIncludesVat, decimal rate)
    {
        if (amountIncludesVat)
        {
            var vat = decimal.Round(amount * rate / (100 + rate), 2, MidpointRounding.AwayFromZero);
            return (amount - vat, vat, amount);
        }

        var vatOnBase = decimal.Round(amount * rate / 100, 2, MidpointRounding.AwayFromZero);
        return (amount, vatOnBase, amount + vatOnBase);
    }

    /// <summary>
    /// A template balances for every amount when both sides take the same number of bases and of
    /// VAT amounts (total = base + VAT). Templates with manual lines are completed by the user.
    /// </summary>
    private static bool IsBalanced(IReadOnlyList<PostingTemplateLineInput> lines)
    {
        if (lines.Any(l => l.Amount == TemplateAmount.Manual))
        {
            return true;
        }

        int bases = 0, vats = 0;
        foreach (var line in lines)
        {
            var sign = line.Side == EntrySide.Debit ? 1 : -1;
            bases += line.Amount is TemplateAmount.Total or TemplateAmount.Base ? sign : 0;
            vats += line.Amount is TemplateAmount.Total or TemplateAmount.Vat ? sign : 0;
        }

        return bases == 0 && vats == 0;
    }

    [GeneratedRegex(@"^[A-Za-z0-9._\-]{1,15}$")]
    private static partial Regex CodePattern();

    [GeneratedRegex(@"^\d{3,9}$")]
    private static partial Regex AccountNumberPattern();
}

public sealed class PostingTemplateLine : Entity, ITenantOwned
{
    private PostingTemplateLine() { }

    internal PostingTemplateLine(
        Guid companyId, Guid templateId, int lineNo, string accountNumber, EntrySide side, TemplateAmount amount, string? text)
    {
        CompanyId = companyId;
        PostingTemplateId = templateId;
        LineNo = lineNo;
        AccountNumber = accountNumber;
        Side = side;
        Amount = amount;
        Text = text;
    }

    public Guid CompanyId { get; private init; }
    public Guid PostingTemplateId { get; private init; }
    public int LineNo { get; private init; }
    public string AccountNumber { get; private init; } = "";
    public EntrySide Side { get; private init; }
    public TemplateAmount Amount { get; private init; }
    public string? Text { get; private init; }
}
