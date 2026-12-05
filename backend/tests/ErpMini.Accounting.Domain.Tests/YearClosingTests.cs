using ErpMini.Accounting.Domain.Accounts;
using ErpMini.Accounting.Domain.Closing;
using Shouldly;

namespace ErpMini.Accounting.Domain.Tests;

public class YearClosingTests
{
    private static readonly ClosingAccounts Accounts = new("701", "702", "710", "431");

    // Year: capital 5000 to bank, invoice 1200 (1000 revenue + 200 VAT), rent 300 unpaid.
    private static readonly AccountBalance[] Balances =
    [
        new("221001", AccountType.Asset, 5000),
        new("311", AccountType.Asset, 1200),
        new("321", AccountType.Liability, -300),
        new("343", AccountType.Liability, -200),
        new("411", AccountType.Liability, -5000),
        new("518", AccountType.Expense, 300),
        new("602", AccountType.Revenue, -1000),
    ];

    private static decimal Net(IEnumerable<ClosingLine> lines, string account) =>
        lines.Where(l => l.AccountNumber == account).Sum(l => l.Debit - l.Credit);

    [Fact]
    public void Profit_is_revenue_minus_expenses()
    {
        YearClosingPlan.Calculate(Balances, Accounts).Profit.ShouldBe(700);
    }

    [Fact]
    public void Every_generated_entry_is_balanced()
    {
        var plan = YearClosingPlan.Calculate(Balances, Accounts);

        foreach (var lines in new[] { plan.ResultClosing, plan.ProfitTransfer, plan.BalanceClosing, plan.Opening })
        {
            lines.Sum(l => l.Debit).ShouldBe(lines.Sum(l => l.Credit));
        }
    }

    [Fact]
    public void Closing_brings_all_accounts_and_the_closing_accounts_to_zero()
    {
        var plan = YearClosingPlan.Calculate(Balances, Accounts);
        var all = plan.ResultClosing.Concat(plan.ProfitTransfer).Concat(plan.BalanceClosing).ToList();

        foreach (var balance in Balances)
        {
            (balance.Balance + Net(all, balance.AccountNumber)).ShouldBe(0, balance.AccountNumber);
        }

        Net(all, "710").ShouldBe(0);
        Net(all, "702").ShouldBe(0);
    }

    [Fact]
    public void Opening_restores_balance_sheet_accounts_and_opens_the_result_on_431()
    {
        var plan = YearClosingPlan.Calculate(Balances, Accounts);

        Net(plan.Opening, "221001").ShouldBe(5000);
        Net(plan.Opening, "321").ShouldBe(-300);
        Net(plan.Opening, "411").ShouldBe(-5000);
        Net(plan.Opening, "431").ShouldBe(-700);
        Net(plan.Opening, "701").ShouldBe(0);
        plan.Opening.ShouldNotContain(l => l.AccountNumber == "518" || l.AccountNumber == "602");
    }

    [Fact]
    public void Loss_opens_as_a_debit_on_431()
    {
        AccountBalance[] balances =
        [
            new("221", AccountType.Asset, 4500),
            new("411", AccountType.Liability, -5000),
            new("518", AccountType.Expense, 500),
        ];

        var plan = YearClosingPlan.Calculate(balances, Accounts);

        plan.Profit.ShouldBe(-500);
        Net(plan.Opening, "431").ShouldBe(500);
        Net(plan.ProfitTransfer, "702").ShouldBe(500);
    }

    [Fact]
    public void Closing_and_off_balance_accounts_are_not_carried_forward()
    {
        AccountBalance[] balances =
        [
            new("701", AccountType.Closing, 0),
            new("751", AccountType.OffBalance, 100),
            new("799", AccountType.OffBalance, -100),
        ];

        var plan = YearClosingPlan.Calculate(balances, Accounts);

        plan.Opening.ShouldBeEmpty();
        plan.BalanceClosing.ShouldBeEmpty();
    }
}
