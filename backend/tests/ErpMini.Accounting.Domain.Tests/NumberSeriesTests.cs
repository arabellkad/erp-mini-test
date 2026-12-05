using ErpMini.Accounting.Domain.Accounts;
using ErpMini.Accounting.Domain.Journal;
using ErpMini.SharedKernel;
using Shouldly;

namespace ErpMini.Accounting.Domain.Tests;

public class NumberSeriesTests
{
    [Fact]
    public void Numbers_are_sequential_and_padded()
    {
        var series = NumberSeries.Create(Guid.NewGuid(), Guid.NewGuid(), "ID", new LocalizedText { ["sk"] = "Interný doklad" }, "ID26");

        series.Take().ShouldBe("ID2600001");
        series.Take().ShouldBe("ID2600002");
        series.NextNumber.ShouldBe(3);
        series.LastNumber.ShouldBe(2);
    }

    [Fact]
    public void Document_type_code_is_validated()
    {
        Should.Throw<DomainException>(() =>
                NumberSeries.Create(Guid.NewGuid(), Guid.NewGuid(), "id", new LocalizedText(), "x"))
            .Error.ShouldBe(AccountingErrors.NumberSeries.InvalidCode);
    }

    private static readonly LocalizedText Names = new() { ["sk"] = "Došlá faktúra" };

    private static string ErrorCode(Action action) => Should.Throw<DomainException>(action).Error.Code;

    [Fact]
    public void Next_number_can_be_raised_but_never_into_used_numbers_or_a_gap()
    {
        var series = NumberSeries.Create(Guid.NewGuid(), Guid.NewGuid(), "DF", Names, "DF26");
        series.Take();
        series.Take();

        ErrorCode(() => series.Update(Names, "DF26", 2, 5)).ShouldBe("accounting.number_series.number_already_used");
        ErrorCode(() => series.Update(Names, "DF26", 1, 5)).ShouldBe("accounting.number_series.number_already_used");

        series.Update(Names, "DF26", 10, 5);
        series.Take().ShouldBe("DF2600010");

        // Numbers 3–9 were skipped; they can never be used afterwards.
        ErrorCode(() => series.Update(Names, "DF26", 5, 5)).ShouldBe("accounting.number_series.number_already_used");
        series.Update(Names, "DF26", 11, 5);
    }

    [Fact]
    public void Format_is_fixed_once_a_number_is_used()
    {
        var series = NumberSeries.Create(Guid.NewGuid(), Guid.NewGuid(), "DF", Names, "DF26");
        series.Update(Names, "FA26", 1, 6); // nothing numbered yet: anything goes
        series.Take().ShouldBe("FA26000001");

        ErrorCode(() => series.Update(Names, "DF26", 2, 6)).ShouldBe("accounting.number_series.format_locked");
        ErrorCode(() => series.Update(Names, "FA26", 2, 5)).ShouldBe("accounting.number_series.format_locked");
        series.Update(new LocalizedText { ["sk"] = "Faktúry" }, "FA26", 2, 6);
    }

    [Theory]
    [InlineData("DF", "DF2", true)]       // DF2600001 = DF + 2600001 = DF2 + 600001
    [InlineData("DF26", "DF", true)]
    [InlineData("DF", "DFX", false)]
    [InlineData("DF26", "DF27", false)]
    [InlineData("ID", "DF", false)]
    public void Prefixes_overlap_when_one_is_the_other_followed_by_digits(string a, string b, bool overlap)
    {
        NumberSeries.PrefixesOverlap(a, b).ShouldBe(overlap);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("DF 26")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTU")]
    public void Prefix_is_required_without_spaces(string? prefix)
    {
        ErrorCode(() => NumberSeries.Create(Guid.NewGuid(), Guid.NewGuid(), "DF", Names, prefix!))
            .ShouldBe("accounting.number_series.invalid_prefix");
        var series = NumberSeries.Create(Guid.NewGuid(), Guid.NewGuid(), "DF", Names, "DF26");
        ErrorCode(() => series.Update(Names, prefix!, 1, 5)).ShouldBe("accounting.number_series.invalid_prefix");
        series.Prefix.ShouldBe("DF26");
    }
}
