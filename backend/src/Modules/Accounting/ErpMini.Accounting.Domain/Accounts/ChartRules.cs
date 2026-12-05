using ErpMini.SharedKernel;

namespace ErpMini.Accounting.Domain.Accounts;

/// <summary>How a company may extend the country's chart of accounts with its own synthetic accounts.</summary>
public enum SyntheticAccountPolicy
{
    /// <summary>Only synthetic accounts of the official chart (SK: rámcová účtová osnova).</summary>
    ChartOnly,

    /// <summary>Own synthetic accounts inside a group (first two digits) of the chart (CZ: směrná účtová osnova).</summary>
    WithinChartGroups,
}

/// <summary>
/// The country's rules for a company's chart of accounts (účtový rozvrh), checked when an account is created.
/// <see cref="AllowedClasses"/> are the classes the app supports: in SK and CZ the financial accounting
/// classes 0–7; classes 8 and 9 (internal/cost accounting) stay closed until the app supports them,
/// because year closing would treat them as financial accounts.
/// </summary>
public sealed record ChartRules(IReadOnlySet<int> AllowedClasses, SyntheticAccountPolicy SyntheticAccounts)
{
    /// <summary>
    /// Checks a new account against the rules and the official chart (<paramref name="chart"/>).
    /// Returns the chart's definition when the number is one of its synthetic accounts.
    /// </summary>
    public ChartTemplateAccount? EnsureAllowed(string number, IReadOnlyList<ChartTemplateAccount> chart)
    {
        Guard.Against(number.Length == 0 || !char.IsAsciiDigit(number[0]) || !AllowedClasses.Contains(number[0] - '0'),
            AccountingErrors.Account.ClassNotAllowed, new Dictionary<string, object?> { ["class"] = number.Length > 0 ? number[..1] : "" });
        if (number.Length != 3)
        {
            return null; // analytic: its synthetic account must exist in the company's chart, checked by the caller
        }

        var official = chart.FirstOrDefault(a => a.Number == number);
        if (official is not null)
        {
            return official;
        }

        Guard.Against(SyntheticAccounts == SyntheticAccountPolicy.ChartOnly, AccountingErrors.Account.SyntheticNotInChart);
        var group = number[..2];
        Guard.Against(!chart.Any(a => a.Number.StartsWith(group, StringComparison.Ordinal)),
            AccountingErrors.Account.GroupNotInChart, new Dictionary<string, object?> { ["group"] = group });
        return null;
    }
}
