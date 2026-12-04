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
    }

    [Fact]
    public void Document_type_code_is_validated()
    {
        Should.Throw<DomainException>(() =>
                NumberSeries.Create(Guid.NewGuid(), Guid.NewGuid(), "id", new LocalizedText(), "x"))
            .Error.ShouldBe(AccountingErrors.NumberSeries.InvalidCode);
    }
}
