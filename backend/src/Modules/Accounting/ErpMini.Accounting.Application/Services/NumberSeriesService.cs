using System.Globalization;
using ErpMini.Accounting.Application.Abstractions;
using ErpMini.Accounting.Contracts;
using ErpMini.Accounting.Domain;
using ErpMini.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Series = ErpMini.Accounting.Domain.Journal.NumberSeries;

namespace ErpMini.Accounting.Application.Services;

public sealed class NumberSeriesService(IAccountingDb db, FiscalYearService years, ITenantContext tenant)
{
    public async Task<IReadOnlyList<NumberSeriesDto>> ListAsync(Guid fiscalYearId, CancellationToken ct) =>
        (await db.NumberSeries.Where(s => s.FiscalYearId == fiscalYearId).OrderBy(s => s.DocumentType).ToListAsync(ct))
        .Select(s => s.ToDto()).ToList();

    public async Task<NumberSeriesDto> CreateAsync(Guid fiscalYearId, CreateNumberSeriesRequest request, CancellationToken ct)
    {
        var year = await years.LoadAsync(fiscalYearId, ct);
        year.EnsureOpen();
        var exists = await db.NumberSeries.AnyAsync(s => s.FiscalYearId == fiscalYearId && s.DocumentType == request.DocumentType, ct);
        Guard.Against(exists, AccountingErrors.NumberSeries.Duplicate);

        var prefix = request.Prefix ?? request.DocumentType + year.StartDate.ToString("yy", CultureInfo.InvariantCulture);
        await EnsurePrefixFreeAsync(fiscalYearId, prefix, exceptId: null, ct);
        var series = Series.Create(
            tenant.RequiredCompanyId,
            fiscalYearId,
            request.DocumentType,
            Mapping.ToLocalized(request.Names),
            prefix,
            request.Padding ?? 5);
        db.NumberSeries.Add(series);
        await db.SaveChangesAsync(ct);
        return series.ToDto();
    }

    public async Task<NumberSeriesDto> UpdateAsync(Guid id, UpdateNumberSeriesRequest request, CancellationToken ct)
    {
        var series = await db.NumberSeries.SingleOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new DomainException(AccountingErrors.NumberSeries.NotFound);
        (await years.LoadAsync(series.FiscalYearId, ct)).EnsureOpen();
        if (request.Prefix != series.Prefix)
        {
            await EnsurePrefixFreeAsync(series.FiscalYearId, request.Prefix, exceptId: series.Id, ct);
        }

        series.Update(Mapping.ToLocalized(request.Names), request.Prefix, request.NextNumber, request.Padding);
        await db.SaveChangesAsync(ct);
        return series.ToDto();
    }

    /// <summary>
    /// Two series of a year whose prefixes are equal, or overlap, could give the same number to
    /// different documents. The unique index on (fiscal year, prefix) settles concurrent requests for
    /// equal prefixes (409); the journal's unique document number is the final guard for overlaps.
    /// </summary>
    private async Task EnsurePrefixFreeAsync(Guid fiscalYearId, string prefix, Guid? exceptId, CancellationToken ct)
    {
        var others = await db.NumberSeries.Where(s => s.FiscalYearId == fiscalYearId && s.Id != exceptId)
            .Select(s => s.Prefix).ToListAsync(ct);
        Guard.Against(others.Contains(prefix), AccountingErrors.NumberSeries.PrefixInUse);
        var overlapping = others.FirstOrDefault(o => Series.PrefixesOverlap(o, prefix));
        Guard.Against(overlapping is not null, AccountingErrors.NumberSeries.PrefixOverlaps,
            new Dictionary<string, object?> { ["prefix"] = overlapping });
    }

    /// <summary>Takes the next document number for the type. Concurrent posts conflict on the row version.</summary>
    internal async Task<string> TakeAsync(Guid fiscalYearId, string documentType, CancellationToken ct)
    {
        var series = await db.NumberSeries.SingleOrDefaultAsync(
                s => s.FiscalYearId == fiscalYearId && s.DocumentType == documentType, ct)
            ?? throw new DomainException(AccountingErrors.NumberSeries.NotFound,
                new Dictionary<string, object?> { ["documentType"] = documentType });
        return series.Take();
    }
}
