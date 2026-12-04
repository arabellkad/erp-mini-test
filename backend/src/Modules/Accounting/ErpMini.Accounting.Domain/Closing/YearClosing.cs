using ErpMini.Accounting.Domain.Accounts;

namespace ErpMini.Accounting.Domain.Closing;

/// <summary>Balance of one account for the whole fiscal year: Σ debit − Σ credit (positive = debit balance).</summary>
public sealed record AccountBalance(string AccountNumber, AccountType Type, decimal Balance);

/// <summary>A generated line, addressed by account number (the next year has its own account ids).</summary>
public sealed record ClosingLine(string AccountNumber, decimal Debit, decimal Credit);

/// <summary>
/// The entries that close a fiscal year and open the next one, following Slovak practice:
/// <list type="number">
/// <item>Result accounts (classes 5, 6) are closed to 710 Účet ziskov a strát.</item>
/// <item>The result (zisk / strata) moves from 710 to 702 Konečný účet súvahový.</item>
/// <item>Balance-sheet accounts are closed to 702.</item>
/// <item>The next year opens balance-sheet accounts against 701 Začiatočný účet súvahový,
/// and the result opens on 431 Výsledok hospodárenia v schvaľovaní.</item>
/// </list>
/// Closing (70x) and off-balance accounts are not carried forward.
/// </summary>
public sealed record YearClosingPlan(
    decimal Profit,
    IReadOnlyList<ClosingLine> ResultClosing,
    IReadOnlyList<ClosingLine> ProfitTransfer,
    IReadOnlyList<ClosingLine> BalanceClosing,
    IReadOnlyList<ClosingLine> Opening)
{
    public const string OpeningBalanceAccount = "701";
    public const string ClosingBalanceAccount = "702";
    public const string ProfitAndLossAccount = "710";
    public const string ResultPendingApprovalAccount = "431";

    public static readonly IReadOnlyList<string> RequiredAccounts =
        [OpeningBalanceAccount, ClosingBalanceAccount, ProfitAndLossAccount, ResultPendingApprovalAccount];

    public static YearClosingPlan Calculate(IEnumerable<AccountBalance> balances)
    {
        var nonZero = balances.Where(b => b.Balance != 0).OrderBy(b => b.AccountNumber, StringComparer.Ordinal).ToList();
        var results = nonZero.Where(b => b.Type is AccountType.Expense or AccountType.Revenue).ToList();
        var balanceSheet = nonZero.Where(b => b.Type is AccountType.Asset or AccountType.Liability).ToList();

        // Profit is a credit balance on the result accounts.
        var profit = -results.Sum(b => b.Balance);

        var resultClosing = CloseAgainst(results, ProfitAndLossAccount);

        var profitTransfer = profit switch
        {
            > 0 => new List<ClosingLine> { new(ProfitAndLossAccount, profit, 0), new(ClosingBalanceAccount, 0, profit) },
            < 0 => [new(ClosingBalanceAccount, -profit, 0), new(ProfitAndLossAccount, 0, -profit)],
            _ => [],
        };

        var balanceClosing = CloseAgainst(balanceSheet, ClosingBalanceAccount);

        var opening = new List<ClosingLine>();
        foreach (var b in balanceSheet)
        {
            opening.Add(b.Balance > 0 ? new ClosingLine(b.AccountNumber, b.Balance, 0) : new ClosingLine(b.AccountNumber, 0, -b.Balance));
        }

        if (profit > 0)
        {
            opening.Add(new ClosingLine(ResultPendingApprovalAccount, 0, profit));
        }
        else if (profit < 0)
        {
            opening.Add(new ClosingLine(ResultPendingApprovalAccount, -profit, 0));
        }

        AddCounterLines(opening, OpeningBalanceAccount);

        return new YearClosingPlan(profit, resultClosing, profitTransfer, balanceClosing, opening);
    }

    /// <summary>Brings every account to zero and books the counter amounts on <paramref name="counterAccount"/>.</summary>
    private static List<ClosingLine> CloseAgainst(IEnumerable<AccountBalance> balances, string counterAccount)
    {
        var lines = balances
            .Select(b => b.Balance > 0 ? new ClosingLine(b.AccountNumber, 0, b.Balance) : new ClosingLine(b.AccountNumber, -b.Balance, 0))
            .ToList();
        AddCounterLines(lines, counterAccount);
        return lines;
    }

    /// <summary>Adds at most one debit and one credit line on the counter account to balance the entry.</summary>
    private static void AddCounterLines(List<ClosingLine> lines, string counterAccount)
    {
        var debit = lines.Sum(l => l.Debit);
        var credit = lines.Sum(l => l.Credit);
        if (credit > 0)
        {
            lines.Add(new ClosingLine(counterAccount, credit, 0));
        }

        if (debit > 0)
        {
            lines.Add(new ClosingLine(counterAccount, 0, debit));
        }
    }
}
