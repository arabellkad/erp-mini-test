using System.Text.RegularExpressions;
using ErpMini.Accounting.Domain.Accounts;
using ErpMini.Accounting.Domain.Tax;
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

/// <summary>
/// How a template treats VAT. <see cref="Kind"/> selects the country's rate by the entry's date;
/// <see cref="CustomRate"/> is used only with <see cref="VatRateKind.Custom"/>. With
/// <see cref="ReverseCharge"/> (prenesenie daňovej povinnosti) the document amount is the base, the
/// supplier is paid the base, and the VAT is self-assessed: it appears on both sides (input and output VAT).
/// </summary>
public sealed record TemplateVat(VatRateKind Kind, decimal? CustomRate = null, bool ReverseCharge = false);

/// <summary>The result of applying a template to a document amount.</summary>
public sealed record AppliedTemplate(decimal? VatRate, decimal Base, decimal Vat, decimal Total, IReadOnlyList<AppliedTemplateLine> Lines);

/// <summary>
/// Predkontácia: a named, reusable posting pattern such as "nákup materiálu: 112 + 343 / 321".
/// Lines name accounts by number, so a template is valid across fiscal years. Applied to a
/// document amount it yields the journal lines, with the VAT split computed from the rate of
/// <see cref="VatKind"/> on the entry's date.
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

    /// <summary>Kind of VAT rate; null when the template has no VAT.</summary>
    public VatRateKind? VatKind { get; private set; }

    /// <summary>The percentage of a <see cref="VatRateKind.Custom"/> rate; null otherwise.</summary>
    public decimal? VatRate { get; private set; }

    /// <summary>Prenesenie daňovej povinnosti (reverse charge).</summary>
    public bool ReverseCharge { get; private set; }

    public TemplateVat? Vat => VatKind is { } kind ? new TemplateVat(kind, VatRate, ReverseCharge) : null;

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
        TemplateVat? vat,
        IEnumerable<PostingTemplateLineInput> lines,
        bool isActive = true)
    {
        var template = new PostingTemplate { CompanyId = companyId };
        template.Update(code, names, agenda, documentType, description, vat, isActive, lines);
        return template;
    }

    public void Update(
        string code,
        LocalizedText names,
        TemplateAgenda agenda,
        string? documentType,
        string? description,
        TemplateVat? vat,
        bool isActive,
        IEnumerable<PostingTemplateLineInput> lines)
    {
        code = code.Trim();
        Guard.Against(!CodePattern().IsMatch(code), AccountingErrors.Template.InvalidCode);
        Guard.Against(vat is { Kind: VatRateKind.Custom } && !IsValidRate(vat.CustomRate), AccountingErrors.Template.InvalidVatRate);

        var input = lines.ToList();
        Guard.Against(input.Count is < 2 or > MaxLines
            || !input.Any(l => l.Side == EntrySide.Debit) || !input.Any(l => l.Side == EntrySide.Credit),
            AccountingErrors.Template.TooFewLines);
        Guard.Against(input.Any(l => !AccountNumberPattern().IsMatch(l.AccountNumber)), AccountingErrors.Account.InvalidNumber);
        Guard.Against(vat is null && input.Any(l => l.Amount is TemplateAmount.Base or TemplateAmount.Vat),
            AccountingErrors.Template.VatWithoutRate);
        Guard.Against(!IsBalanced(input, vat?.ReverseCharge == true), AccountingErrors.Template.Unbalanced);

        Code = code;
        Names = names;
        Agenda = agenda;
        DocumentType = string.IsNullOrWhiteSpace(documentType) ? null : documentType.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        VatKind = vat?.Kind;
        VatRate = vat is { Kind: VatRateKind.Custom } ? vat.CustomRate : null;
        ReverseCharge = vat?.ReverseCharge ?? false;
        IsActive = isActive;

        _lines.Clear();
        _lines.AddRange(input.Select((l, i) => new PostingTemplateLine(
            CompanyId, Id, i + 1, l.AccountNumber, l.Side, l.Amount, string.IsNullOrWhiteSpace(l.Text) ? null : l.Text.Trim())));
    }

    /// <summary>
    /// Journal lines for a document of <paramref name="amount"/>. The amount includes VAT when
    /// <paramref name="amountIncludesVat"/> is true (celková suma), else it is the base (základ); with
    /// reverse charge it is always the base. The rate is the one of <see cref="VatKind"/> valid on
    /// <paramref name="date"/>, unless <paramref name="rateOverride"/> sets it for this document.
    /// Lines whose computed amount is zero (e.g. VAT at 0 %) are left out.
    /// </summary>
    public AppliedTemplate Apply(
        decimal amount, bool amountIncludesVat, VatRateTable rates, DateOnly date, decimal? rateOverride = null)
    {
        Guard.Against(!IsActive, AccountingErrors.Template.Inactive);
        Guard.Against(amount == 0, AccountingErrors.Template.ZeroAmount);
        Guard.Against(decimal.Round(amount, 2) != amount, AccountingErrors.Entry.InvalidAmount);
        Guard.Against(rateOverride is not null && !IsValidRate(rateOverride), AccountingErrors.Template.InvalidVatRate);

        decimal? rate = VatKind switch
        {
            null => null,
            _ when rateOverride is not null => rateOverride,
            VatRateKind.Custom => VatRate,
            { } kind => rates.RateFor(kind, date),
        };

        var (vatBase, vat, total) = ReverseCharge
            ? (amount, decimal.Round(amount * rate!.Value / 100, 2, MidpointRounding.AwayFromZero), amount)
            : SplitVat(amount, amountIncludesVat, rate ?? 0);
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

    private static bool IsValidRate(decimal? rate) => rate is { } r && r >= 0 && r <= 100 && decimal.Round(r, 2) == r;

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
    /// VAT amounts. The total is base + VAT, except with reverse charge, where it is the base alone
    /// and the self-assessed VAT must appear on both sides. Templates with manual lines are completed
    /// by the user.
    /// </summary>
    private static bool IsBalanced(IReadOnlyList<PostingTemplateLineInput> lines, bool reverseCharge)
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
            vats += line.Amount is TemplateAmount.Vat || (line.Amount is TemplateAmount.Total && !reverseCharge) ? sign : 0;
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

/// <summary>A standard predkontácia of a country pack; companies get a copy they can change.</summary>
public sealed record StandardPostingTemplate(
    string Code,
    LocalizedText Names,
    TemplateAgenda Agenda,
    string DocumentType,
    TemplateVat? Vat,
    IReadOnlyList<PostingTemplateLineInput> Lines)
{
    public PostingTemplate CreateFor(Guid companyId) =>
        PostingTemplate.Create(companyId, Code, new LocalizedText(Names), Agenda, DocumentType, null, Vat, Lines);
}
