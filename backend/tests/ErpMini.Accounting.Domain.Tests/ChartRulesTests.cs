using ErpMini.Accounting.Domain.Accounts;
using ErpMini.SharedKernel;
using Shouldly;

namespace ErpMini.Accounting.Domain.Tests;

public class ChartRulesTests
{
    private static readonly IReadOnlyList<ChartTemplateAccount> Chart =
    [
        new("221", AccountType.Asset, null, new LocalizedText { ["sk"] = "Bankové účty" }),
        new("518", AccountType.Expense, true, new LocalizedText { ["sk"] = "Ostatné služby" }),
        new("710", AccountType.Closing, null, new LocalizedText { ["sk"] = "Účet ziskov a strát" }),
    ];

    private static readonly HashSet<int> Financial = [0, 1, 2, 3, 4, 5, 6, 7];

    private static string ErrorCode(Action action) => Should.Throw<DomainException>(action).Error.Code;

    [Theory]
    [InlineData("899")]
    [InlineData("901")]
    [InlineData("901001")]
    public void Internal_accounting_classes_are_rejected(string number)
    {
        foreach (var policy in Enum.GetValues<SyntheticAccountPolicy>())
        {
            ErrorCode(() => new ChartRules(Financial, policy).EnsureAllowed(number, Chart)).ShouldBe("accounting.account.class_not_allowed");
        }
    }

    [Fact]
    public void Chart_only_allows_official_synthetic_accounts_and_any_analytic_account()
    {
        var rules = new ChartRules(Financial, SyntheticAccountPolicy.ChartOnly);

        rules.EnsureAllowed("518", Chart)!.Type.ShouldBe(AccountType.Expense);
        rules.EnsureAllowed("518100", Chart).ShouldBeNull();
        ErrorCode(() => rules.EnsureAllowed("519", Chart)).ShouldBe("accounting.account.synthetic_not_in_chart");
    }

    [Fact]
    public void Within_groups_allows_own_synthetic_accounts_only_in_existing_groups()
    {
        var rules = new ChartRules(Financial, SyntheticAccountPolicy.WithinChartGroups);

        rules.EnsureAllowed("519", Chart).ShouldBeNull();     // group 51 exists
        rules.EnsureAllowed("518", Chart).ShouldNotBeNull();  // official account
        ErrorCode(() => rules.EnsureAllowed("589", Chart)).ShouldBe("accounting.account.group_not_in_chart");
    }
}
