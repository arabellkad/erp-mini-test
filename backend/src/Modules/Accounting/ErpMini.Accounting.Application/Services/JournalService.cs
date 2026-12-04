using ErpMini.Accounting.Application.Abstractions;
using ErpMini.Accounting.Contracts;
using ErpMini.Accounting.Domain;
using ErpMini.Accounting.Domain.Journal;
using ErpMini.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace ErpMini.Accounting.Application.Services;

public sealed record JournalQuery(
    Guid? FiscalYearId,
    DateOnly? From,
    DateOnly? To,
    string? Status,
    string? DocumentType,
    string? AccountNumber,
    string? Search,
    int Page = 1,
    int PageSize = 50);

public sealed class JournalService(
    IAccountingDb db,
    FiscalYearService years,
    AccountService accounts,
    NumberSeriesService numberSeries,
    ITenantContext tenant,
    ICurrentUser user,
    IClock clock) : IJournalPostingApi
{
    public async Task<PagedResult<JournalEntrySummaryDto>> ListAsync(JournalQuery query, CancellationToken ct)
    {
        var q = db.JournalEntries.AsNoTracking();
        if (query.FiscalYearId is { } yearId) q = q.Where(e => e.FiscalYearId == yearId);
        if (query.From is { } from) q = q.Where(e => e.AccountingDate >= from);
        if (query.To is { } to) q = q.Where(e => e.AccountingDate <= to);
        if (Enum.TryParse<EntryStatus>(query.Status, true, out var status)) q = q.Where(e => e.Status == status);
        if (!string.IsNullOrWhiteSpace(query.DocumentType)) q = q.Where(e => e.DocumentType == query.DocumentType);
        if (!string.IsNullOrWhiteSpace(query.AccountNumber))
        {
            var number = query.AccountNumber;
            q = q.Where(e => db.JournalLines.Any(l => l.JournalEntryId == e.Id && l.AccountNumber.StartsWith(number)));
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim().ToLower();
            q = q.Where(e => e.Description.ToLower().Contains(search) || (e.Number != null && e.Number.ToLower().Contains(search)));
        }

        var pageSize = Math.Clamp(query.PageSize, 1, 500);
        var page = Math.Max(1, query.Page);
        var total = await q.CountAsync(ct);
        var items = await q
            .OrderByDescending(e => e.AccountingDate).ThenByDescending(e => e.Number).ThenByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(e => new
            {
                e.Id, e.DocumentType, e.Number, e.DocumentDate, e.AccountingDate, e.Description, e.Status, e.Kind, e.ReversedById,
                TotalDebit = db.JournalLines.Where(l => l.JournalEntryId == e.Id).Sum(l => l.Debit),
            })
            .ToListAsync(ct);

        return new PagedResult<JournalEntrySummaryDto>(
            items.Select(e => new JournalEntrySummaryDto(e.Id, e.DocumentType, e.Number, e.DocumentDate, e.AccountingDate,
                e.Description, e.Status.ToCamel(), e.Kind.ToCamel(), e.TotalDebit, e.ReversedById is not null)).ToList(),
            page, pageSize, total);
    }

    public async Task<JournalEntryDto> GetAsync(Guid id, CancellationToken ct) => await ToDtoAsync(await LoadAsync(id, ct), ct);

    public async Task<JournalEntryDto> CreateDraftAsync(JournalEntryRequest request, CancellationToken ct)
    {
        var entry = await BuildDraftAsync(request, ct);
        db.JournalEntries.Add(entry);
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(entry, ct);
    }

    public async Task<JournalEntryDto> UpdateDraftAsync(Guid id, JournalEntryRequest request, CancellationToken ct)
    {
        var entry = await LoadAsync(id, ct);
        Guard.Against(entry.Status != EntryStatus.Draft, AccountingErrors.Entry.NotDraft);
        var year = await years.ForDateAsync(request.AccountingDate, ct);
        Guard.Against(year.Id != entry.FiscalYearId, AccountingErrors.Period.DateOutsideYear);
        year.EnsureCanPost(request.AccountingDate, EntryKind.Regular);

        var lines = await ResolveLinesAsync(year.Id, request.Lines, ct);
        entry.UpdateDraft(request.DocumentType, request.DocumentDate, request.AccountingDate,
            request.Description.Trim(), lines, request.ExternalReference);
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(entry, ct);
    }

    public async Task DeleteDraftAsync(Guid id, CancellationToken ct)
    {
        var entry = await LoadAsync(id, ct);
        entry.EnsureDeletable();
        db.JournalEntries.Remove(entry);
        await db.SaveChangesAsync(ct);
    }

    public async Task<JournalEntryDto> PostAsync(Guid id, CancellationToken ct)
    {
        var entry = await LoadAsync(id, ct);
        await PostEntryAsync(entry, ct);
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(entry, ct);
    }

    /// <summary>Creates and posts in one step. This is how other modules post (see <see cref="IJournalPostingApi"/>).</summary>
    public async Task<JournalEntryDto> PostAsync(JournalEntryRequest request, CancellationToken cancellationToken = default)
    {
        var entry = await BuildDraftAsync(request, cancellationToken);
        db.JournalEntries.Add(entry);
        await PostEntryAsync(entry, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await ToDtoAsync(entry, cancellationToken);
    }

    /// <summary>Storno: posts a reversal with negated amounts and links both entries.</summary>
    public async Task<JournalEntryDto> ReverseAsync(Guid id, ReverseEntryRequest request, CancellationToken ct)
    {
        var original = await LoadAsync(id, ct);
        var date = request.AccountingDate ?? original.AccountingDate;
        var description = string.IsNullOrWhiteSpace(request.Description)
            ? $"Storno {original.Number}"
            : request.Description.Trim();

        var reversal = original.CreateReversal(date, description, user.RequiredUserId, clock.UtcNow);
        var year = await years.ForDateAsync(date, ct);
        Guard.Against(year.Id != original.FiscalYearId, AccountingErrors.Period.DateOutsideYear);

        db.JournalEntries.Add(reversal);
        await PostEntryAsync(reversal, ct);
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(reversal, ct);
    }

    internal async Task PostEntryAsync(JournalEntry entry, CancellationToken ct)
    {
        var year = await years.LoadAsync(entry.FiscalYearId, ct);
        year.EnsureCanPost(entry.AccountingDate, entry.Kind);
        if (entry.Kind is EntryKind.Regular or EntryKind.Reversal)
        {
            // Accounts may have been deactivated or got analytic accounts since the draft was saved.
            await accounts.ResolvePostableAsync(year.Id, entry.Lines.Select(l => l.AccountNumber), ct);
        }

        var number = await numberSeries.TakeAsync(year.Id, entry.DocumentType, ct);
        entry.Post(number, user.RequiredUserId, clock.UtcNow);
    }

    private async Task<JournalEntry> BuildDraftAsync(JournalEntryRequest request, CancellationToken ct)
    {
        var year = await years.ForDateAsync(request.AccountingDate, ct);
        year.EnsureCanPost(request.AccountingDate, EntryKind.Regular);
        var lines = await ResolveLinesAsync(year.Id, request.Lines, ct);
        return JournalEntry.CreateDraft(tenant.RequiredCompanyId, year.Id, request.DocumentType, request.DocumentDate,
            request.AccountingDate, request.Description.Trim(), lines, request.ExternalReference,
            user.RequiredUserId, clock.UtcNow);
    }

    private async Task<List<JournalLineInput>> ResolveLinesAsync(
        Guid fiscalYearId, IReadOnlyList<JournalLineRequest> lines, CancellationToken ct)
    {
        var resolved = await accounts.ResolvePostableAsync(fiscalYearId, lines.Select(l => l.AccountNumber), ct);
        return lines.Select(l => new JournalLineInput(resolved[l.AccountNumber].Id, l.AccountNumber, l.Debit, l.Credit, l.Text)).ToList();
    }

    private async Task<JournalEntry> LoadAsync(Guid id, CancellationToken ct) =>
        await db.JournalEntries.Include(e => e.Lines).SingleOrDefaultAsync(e => e.Id == id, ct)
        ?? throw new DomainException(AccountingErrors.Entry.NotFound);

    private async Task<JournalEntryDto> ToDtoAsync(JournalEntry entry, CancellationToken ct)
    {
        var ids = entry.Lines.Select(l => l.AccountId).Distinct().ToList();
        var names = (await db.Accounts.Where(a => ids.Contains(a.Id)).ToListAsync(ct))
            .ToDictionary(a => a.Id, a => a.Names.Get(Mapping.Language));
        return entry.ToDto(names);
    }
}
