using ErpMini.SharedKernel;

namespace ErpMini.Accounting.Domain.FiscalYears;

public enum FiscalYearStatus
{
    Open = 0,
    Closed = 1,
}

public enum PeriodStatus
{
    Open = 0,
    Locked = 1,
}

/// <summary>
/// Účtovné obdobie. Usually the calendar year, but it may be a hospodársky rok, and the first or a
/// changed one may be longer, up to the country's maximum (15 months in Slovakia). Split into monthly
/// accounting periods.
/// </summary>
public sealed class FiscalYear : AggregateRoot, ITenantOwned
{
    private readonly List<AccountingPeriod> _periods = [];

    private FiscalYear() { }

    public Guid CompanyId { get; private init; }
    public string Code { get; private set; } = "";
    public DateOnly StartDate { get; private init; }
    public DateOnly EndDate { get; private init; }
    public FiscalYearStatus Status { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }
    public Guid? ClosedBy { get; private set; }
    public IReadOnlyList<AccountingPeriod> Periods => _periods.OrderBy(p => p.Number).ToList();

    public const int DefaultMaxMonths = 15;

    public static FiscalYear Create(Guid companyId, DateOnly start, DateOnly end, string? code = null, int maxMonths = DefaultMaxMonths)
    {
        var months = (end.Year - start.Year) * 12 + end.Month - start.Month + 1;
        Guard.Against(
            start.Day != 1 || end.Day != DateTime.DaysInMonth(end.Year, end.Month) || end < start || months > maxMonths,
            AccountingErrors.FiscalYear.InvalidRange);

        var year = new FiscalYear
        {
            CompanyId = companyId,
            StartDate = start,
            EndDate = end,
            Code = string.IsNullOrWhiteSpace(code) ? DefaultCode(start, end) : code.Trim(),
            Status = FiscalYearStatus.Open,
        };

        for (var i = 0; i < months; i++)
        {
            var periodStart = start.AddMonths(i);
            var periodEnd = periodStart.AddMonths(1).AddDays(-1);
            year._periods.Add(new AccountingPeriod(year.Id, i + 1, periodStart, periodEnd));
        }

        return year;
    }

    /// <summary>The fiscal year that follows this one, with the same length.</summary>
    public (DateOnly Start, DateOnly End) NextRange()
    {
        var start = EndDate.AddDays(1);
        var months = _periods.Count == 0 ? 12 : Math.Min(_periods.Count, 12);
        return (start, start.AddMonths(months).AddDays(-1));
    }

    public bool Contains(DateOnly date) => date >= StartDate && date <= EndDate;

    public bool Overlaps(DateOnly start, DateOnly end) => start <= EndDate && end >= StartDate;

    public AccountingPeriod PeriodFor(DateOnly date) =>
        _periods.SingleOrDefault(p => date >= p.StartDate && date <= p.EndDate)
        ?? throw new DomainException(AccountingErrors.Period.DateOutsideYear);

    /// <summary>
    /// Regular entries need an open year and an open period. Year-closing entries are created while
    /// every period is locked, and the opening entry ignores locks, because closing owns both.
    /// </summary>
    public void EnsureCanPost(DateOnly accountingDate, Journal.EntryKind kind)
    {
        Guard.Against(Status == FiscalYearStatus.Closed, AccountingErrors.FiscalYear.Closed);
        var period = PeriodFor(accountingDate);
        if (kind is Journal.EntryKind.Regular or Journal.EntryKind.Reversal)
        {
            Guard.Against(period.Status == PeriodStatus.Locked, AccountingErrors.Period.Locked,
                new Dictionary<string, object?> { ["period"] = period.Number });
        }
    }

    public void EnsureOpen() => Guard.Against(Status == FiscalYearStatus.Closed, AccountingErrors.FiscalYear.Closed);

    public void LockPeriod(int number)
    {
        EnsureOpen();
        GetPeriod(number).Status = PeriodStatus.Locked;
    }

    public void UnlockPeriod(int number)
    {
        EnsureOpen();
        GetPeriod(number).Status = PeriodStatus.Open;
    }

    public void LockAllPeriods()
    {
        EnsureOpen();
        foreach (var period in _periods)
        {
            period.Status = PeriodStatus.Locked;
        }
    }

    public void MarkClosed(Guid userId, DateTimeOffset now)
    {
        EnsureOpen();
        Guard.Against(_periods.Any(p => p.Status == PeriodStatus.Open), AccountingErrors.Period.Locked);
        Status = FiscalYearStatus.Closed;
        ClosedAt = now;
        ClosedBy = userId;
    }

    /// <summary>Reopens the year. Periods stay locked; unlock the ones that need corrections.</summary>
    public void Reopen()
    {
        Guard.Against(Status != FiscalYearStatus.Closed, AccountingErrors.FiscalYear.NotClosed);
        Status = FiscalYearStatus.Open;
        ClosedAt = null;
        ClosedBy = null;
    }

    private AccountingPeriod GetPeriod(int number) =>
        _periods.SingleOrDefault(p => p.Number == number)
        ?? throw new DomainException(AccountingErrors.Period.NotFound);

    private static string DefaultCode(DateOnly start, DateOnly end) =>
        start is { Month: 1, Day: 1 } && end.Year == start.Year
            ? start.Year.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : $"{start:yyyy-MM}/{end:yyyy-MM}";
}

/// <summary>Accounting period (usually one month) inside a fiscal year.</summary>
public sealed class AccountingPeriod : Entity
{
    private AccountingPeriod() { }

    internal AccountingPeriod(Guid fiscalYearId, int number, DateOnly start, DateOnly end)
    {
        FiscalYearId = fiscalYearId;
        Number = number;
        StartDate = start;
        EndDate = end;
        Status = PeriodStatus.Open;
    }

    public Guid FiscalYearId { get; private init; }
    public int Number { get; private init; }
    public DateOnly StartDate { get; private init; }
    public DateOnly EndDate { get; private init; }
    public PeriodStatus Status { get; internal set; }
}
