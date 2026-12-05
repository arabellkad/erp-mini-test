using ErpMini.Accounting.Domain.Accounts;
using ErpMini.SharedKernel;
using Shouldly;

namespace ErpMini.Accounting.Domain.Tests;

public class AccountTests
{
    private static Account Synthetic(string number = "221", AccountType type = AccountType.Asset) =>
        Account.CreateSynthetic(Guid.NewGuid(), Guid.NewGuid(), number,
            new LocalizedText { ["sk"] = "Bankové účty", ["en"] = "Bank accounts" }, type, null);

    [Fact]
    public void Analytic_account_extends_its_synthetic_account()
    {
        var analytic = Synthetic().CreateAnalytic("221001", new LocalizedText { ["sk"] = "Tatra banka" }, null);

        analytic.SyntheticNumber.ShouldBe("221");
        analytic.IsSynthetic.ShouldBeFalse();
        analytic.AccountClass.ShouldBe(2);
        analytic.Type.ShouldBe(AccountType.Asset);
    }

    [Theory]
    [InlineData("311001")]
    [InlineData("221")]
    [InlineData("2210012345")]
    [InlineData("22a1")]
    public void Analytic_number_must_start_with_the_synthetic_number(string number)
    {
        Should.Throw<DomainException>(() => Synthetic().CreateAnalytic(number, new LocalizedText { ["sk"] = "x" }, null))
            .Error.ShouldBe(AccountingErrors.Account.InvalidNumber);
    }

    [Fact]
    public void Tax_relevance_applies_to_result_accounts_only()
    {
        Synthetic().TaxRelevant.ShouldBeNull();
        Synthetic("513", AccountType.Expense).CreateAnalytic("513100", new LocalizedText { ["sk"] = "Reprezentácia" }, false)
            .TaxRelevant.ShouldBe(false);
    }

    [Fact]
    public void Name_falls_back_to_english_then_to_any_language()
    {
        var names = new LocalizedText { ["sk"] = "Bankové účty", ["en"] = "Bank accounts" };

        names.Get("sk").ShouldBe("Bankové účty");
        names.Get("cs").ShouldBe("Bank accounts");
        new LocalizedText { ["sk"] = "Bankové účty" }.Get("cs").ShouldBe("Bankové účty");
    }
}
