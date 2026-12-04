using ErpMini.Accounting.Domain;
using ErpMini.Accounting.Domain.FiscalYears;
using ErpMini.Accounting.Domain.Journal;
using ErpMini.SharedKernel;
using Shouldly;

namespace ErpMini.Accounting.Domain.Tests;

public class FiscalYearTests
{
    private static FiscalYear Calendar2026() =>
        FiscalYear.Create(Guid.NewGuid(), new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));

    [Fact]
    public void Calendar_year_has_twelve_monthly_periods()
    {
        var year = Calendar2026();

        year.Code.ShouldBe("2026");
        year.Periods.Count.ShouldBe(12);
        year.Periods[1].StartDate.ShouldBe(new DateOnly(2026, 2, 1));
        year.Periods[1].EndDate.ShouldBe(new DateOnly(2026, 2, 28));
    }

    [Fact]
    public void Business_year_and_extended_first_year_are_allowed()
    {
        FiscalYear.Create(Guid.NewGuid(), new DateOnly(2026, 7, 1), new DateOnly(2027, 6, 30)).Code.ShouldBe("2026-07/2027-06");
        FiscalYear.Create(Guid.NewGuid(), new DateOnly(2026, 10, 1), new DateOnly(2027, 12, 31)).Periods.Count.ShouldBe(15);
    }

    [Theory]
    [InlineData("2026-01-02", "2026-12-31")]
    [InlineData("2026-01-01", "2026-12-30")]
    [InlineData("2026-01-01", "2027-04-30")]
    public void Invalid_ranges_are_rejected(string start, string end)
    {
        Should.Throw<DomainException>(() => FiscalYear.Create(Guid.NewGuid(), DateOnly.Parse(start), DateOnly.Parse(end)))
            .Error.ShouldBe(AccountingErrors.FiscalYear.InvalidRange);
    }

    [Fact]
    public void Locked_period_rejects_regular_entries_but_not_closing_entries()
    {
        var year = Calendar2026();
        year.LockPeriod(3);
        var date = new DateOnly(2026, 3, 15);

        Should.Throw<DomainException>(() => year.EnsureCanPost(date, EntryKind.Regular))
            .Error.ShouldBe(AccountingErrors.Period.Locked);
        Should.NotThrow(() => year.EnsureCanPost(date, EntryKind.Closing));
        Should.NotThrow(() => year.EnsureCanPost(new DateOnly(2026, 4, 1), EntryKind.Regular));
    }

    [Fact]
    public void Closed_year_rejects_everything_until_reopened()
    {
        var year = Calendar2026();
        year.LockAllPeriods();
        year.MarkClosed(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Should.Throw<DomainException>(() => year.EnsureCanPost(new DateOnly(2026, 5, 1), EntryKind.Closing))
            .Error.ShouldBe(AccountingErrors.FiscalYear.Closed);

        year.Reopen();
        year.Status.ShouldBe(FiscalYearStatus.Open);
    }

    [Fact]
    public void Date_outside_the_year_is_rejected()
    {
        Should.Throw<DomainException>(() => Calendar2026().EnsureCanPost(new DateOnly(2027, 1, 1), EntryKind.Regular))
            .Error.ShouldBe(AccountingErrors.Period.DateOutsideYear);
    }

    [Fact]
    public void Next_range_follows_the_year()
    {
        Calendar2026().NextRange().ShouldBe((new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31)));
    }
}
