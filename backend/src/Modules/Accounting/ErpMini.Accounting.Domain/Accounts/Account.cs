using System.Text.RegularExpressions;
using ErpMini.SharedKernel;

namespace ErpMini.Accounting.Domain.Accounts;

/// <summary>How an account behaves in the balance sheet / income statement and at year closing.</summary>
public enum AccountType
{
    /// <summary>Súvahový aktívny účet (classes 0–4).</summary>
    Asset = 0,

    /// <summary>Súvahový pasívny účet (classes 0–4).</summary>
    Liability = 1,

    /// <summary>Výsledkový účet – náklady (class 5).</summary>
    Expense = 2,

    /// <summary>Výsledkový účet – výnosy (class 6).</summary>
    Revenue = 3,

    /// <summary>Uzávierkový účet (70x).</summary>
    Closing = 4,

    /// <summary>Podsúvahový účet (75x–79x).</summary>
    OffBalance = 5,
}

/// <summary>
/// An account of a company's účtový rozvrh for one fiscal year. A synthetic account has the
/// 3-digit number from the účtová osnova; an analytic account extends it (311 → 311001).
/// </summary>
public sealed partial class Account : Entity, ITenantOwned
{
    private Account() { }

    public Guid CompanyId { get; private init; }
    public Guid FiscalYearId { get; private init; }
    public string Number { get; private init; } = "";
    public string SyntheticNumber => Number[..3];
    public bool IsSynthetic => Number.Length == 3;
    public int AccountClass => Number[0] - '0';
    public LocalizedText Names { get; private set; } = new();
    public AccountType Type { get; private init; }

    /// <summary>Daňový (true) / nedaňový (false) for expense and revenue accounts; null for others.</summary>
    public bool? TaxRelevant { get; private set; }

    public bool IsActive { get; private set; } = true;

    public static Account CreateSynthetic(
        Guid companyId, Guid fiscalYearId, string number, LocalizedText names, AccountType type, bool? taxRelevant)
    {
        Guard.Against(!SyntheticPattern().IsMatch(number), AccountingErrors.Account.InvalidNumber);
        return new Account
        {
            CompanyId = companyId,
            FiscalYearId = fiscalYearId,
            Number = number,
            Names = names,
            Type = type,
            TaxRelevant = IsResult(type) ? taxRelevant ?? true : null,
        };
    }

    public Account CreateAnalytic(string number, LocalizedText names, bool? taxRelevant)
    {
        Guard.Against(!IsSynthetic, AccountingErrors.Account.InvalidNumber);
        Guard.Against(!AnalyticPattern().IsMatch(number) || !number.StartsWith(Number, StringComparison.Ordinal),
            AccountingErrors.Account.InvalidNumber);
        return new Account
        {
            CompanyId = CompanyId,
            FiscalYearId = FiscalYearId,
            Number = number,
            Names = names,
            Type = Type,
            TaxRelevant = IsResult(Type) ? taxRelevant ?? TaxRelevant ?? true : null,
        };
    }

    /// <summary>Copy of this account into another fiscal year (účtový rozvrh carried forward).</summary>
    public Account CopyTo(Guid fiscalYearId) => new()
    {
        CompanyId = CompanyId,
        FiscalYearId = fiscalYearId,
        Number = Number,
        Names = Names,
        Type = Type,
        TaxRelevant = TaxRelevant,
        IsActive = IsActive,
    };

    public void Update(LocalizedText names, bool? taxRelevant)
    {
        Names = names;
        if (IsResult(Type))
        {
            TaxRelevant = taxRelevant ?? TaxRelevant;
        }
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;

    public bool IsBalanceSheet => Type is AccountType.Asset or AccountType.Liability;

    public bool IsResultAccount => IsResult(Type);

    private static bool IsResult(AccountType type) => type is AccountType.Expense or AccountType.Revenue;

    [GeneratedRegex(@"^\d{3}$")]
    private static partial Regex SyntheticPattern();

    [GeneratedRegex(@"^\d{4,9}$")]
    private static partial Regex AnalyticPattern();
}

/// <summary>Names per language code (sk, en, cs, pl, hu, …).</summary>
public sealed class LocalizedText : Dictionary<string, string>
{
    public LocalizedText() : base(StringComparer.OrdinalIgnoreCase) { }

    public LocalizedText(IDictionary<string, string> values) : base(values, StringComparer.OrdinalIgnoreCase) { }

    /// <summary>The name in <paramref name="language"/>, else English, else any (names are stored in the instance's languages).</summary>
    public string Get(string language) =>
        TryGetValue(language, out var value) ? value
        : TryGetValue("en", out var en) ? en
        : Values.FirstOrDefault() ?? "";
}

/// <summary>One account of the standard účtová osnova template.</summary>
public sealed record ChartTemplateAccount(string Number, AccountType Type, bool? TaxRelevant, LocalizedText Names);
