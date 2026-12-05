using System.Globalization;
using ErpMini.Accounting.Application.Abstractions;
using ErpMini.Accounting.Contracts;
using ErpMini.Accounting.Domain;
using ErpMini.Accounting.Domain.Accounts;
using ErpMini.Accounting.Domain.FiscalYears;
using ErpMini.Accounting.Domain.Journal;
using ErpMini.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace ErpMini.Accounting.Application.Services;

public sealed class FiscalYearService(IAccountingDb db, IAccountingCountryPack pack, ITenantContext tenant, PostingTemplateService postingTemplates)
{
    public async Task<IReadOnlyList<FiscalYearDto>> ListAsync(CancellationToken ct) =>
        (await db.FiscalYears.Include(y => y.Periods).OrderByDescending(y => y.StartDate).ToListAsync(ct))
        .Select(y => y.ToDto()).ToList();

    public async Task<FiscalYearDto> GetAsync(Guid id, CancellationToken ct) => (await LoadAsync(id, ct)).ToDto();

    public async Task<FiscalYearDto> CreateAsync(CreateFiscalYearRequest request, CancellationToken ct)
    {
        var year = await CreateYearAsync(request.StartDate, request.EndDate, request.Code, request.CopyChartFromFiscalYearId, ct);
        await db.SaveChangesAsync(ct);
        return year.ToDto();
    }

    /// <summary>
    /// Creates the year with its chart of accounts and number series, without saving.
    /// Used by <see cref="CreateAsync"/> and by year closing (which creates the next year).
    /// </summary>
    internal async Task<FiscalYear> CreateYearAsync(
        DateOnly start, DateOnly end, string? code, Guid? copyChartFrom, CancellationToken ct)
    {
        var companyId = tenant.RequiredCompanyId;
        var year = FiscalYear.Create(companyId, start, end, code, pack.MaxFiscalYearMonths);

        var overlaps = await db.FiscalYears.AnyAsync(y => y.StartDate <= end && y.EndDate >= start, ct);
        Guard.Against(overlaps, AccountingErrors.FiscalYear.Overlaps);

        var source = copyChartFrom is { } sourceId
            ? await db.FiscalYears.SingleOrDefaultAsync(y => y.Id == sourceId, ct)
              ?? throw new DomainException(AccountingErrors.FiscalYear.NotFound)
            : await db.FiscalYears.Where(y => y.EndDate < start).OrderByDescending(y => y.EndDate).FirstOrDefaultAsync(ct);

        db.FiscalYears.Add(year);

        if (source is null)
        {
            db.Accounts.AddRange(pack.ChartOfAccounts.Select(t =>
                Account.CreateSynthetic(companyId, year.Id, t.Number, new LocalizedText(t.Names), t.Type, t.TaxRelevant)));
            db.NumberSeries.AddRange(pack.NumberSeries.Select(s =>
                Domain.Journal.NumberSeries.Create(companyId, year.Id, s.DocumentType, new LocalizedText(s.Names), DefaultPrefix(s.DocumentType, start))));

            // A company's first fiscal year also brings the standard predkontácie.
            if (!await db.FiscalYears.AnyAsync(ct))
            {
                await postingTemplates.AddMissingStandardAsync(ct);
            }
        }
        else
        {
            var accounts = await db.Accounts.AsNoTracking().Where(a => a.FiscalYearId == source.Id).ToListAsync(ct);
            db.Accounts.AddRange(accounts.Select(a => a.CopyTo(year.Id)));

            var series = await db.NumberSeries.AsNoTracking().Where(s => s.FiscalYearId == source.Id).ToListAsync(ct);
            db.NumberSeries.AddRange(series.Select(s =>
                Domain.Journal.NumberSeries.Create(companyId, year.Id, s.DocumentType, s.Names, DefaultPrefix(s.DocumentType, start), s.Padding)));
        }

        return year;
    }

    public async Task<FiscalYearDto> LockPeriodAsync(Guid id, int period, bool locked, CancellationToken ct)
    {
        var year = await LoadAsync(id, ct);
        if (locked)
        {
            year.LockPeriod(period);
        }
        else
        {
            year.UnlockPeriod(period);
        }

        await db.SaveChangesAsync(ct);
        return year.ToDto();
    }

    internal async Task<FiscalYear> LoadAsync(Guid id, CancellationToken ct) =>
        await db.FiscalYears.Include(y => y.Periods).SingleOrDefaultAsync(y => y.Id == id, ct)
        ?? throw new DomainException(AccountingErrors.FiscalYear.NotFound);

    internal async Task<FiscalYear> ForDateAsync(DateOnly date, CancellationToken ct) =>
        await db.FiscalYears.Include(y => y.Periods).SingleOrDefaultAsync(y => y.StartDate <= date && y.EndDate >= date, ct)
        ?? throw new DomainException(AccountingErrors.FiscalYear.NotFound.WithMessage(
            $"No fiscal year contains {date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}."));

    private static string DefaultPrefix(string documentType, DateOnly start) =>
        documentType + start.ToString("yy", CultureInfo.InvariantCulture);
}
