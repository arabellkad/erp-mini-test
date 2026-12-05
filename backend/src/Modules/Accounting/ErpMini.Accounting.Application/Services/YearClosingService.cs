using ErpMini.Accounting.Application.Abstractions;
using ErpMini.Accounting.Contracts;
using ErpMini.Accounting.Domain;
using ErpMini.Accounting.Domain.Accounts;
using ErpMini.Accounting.Domain.Closing;
using ErpMini.Accounting.Domain.FiscalYears;
using ErpMini.Accounting.Domain.Journal;
using ErpMini.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace ErpMini.Accounting.Application.Services;

/// <summary>
/// Year closing (účtovná uzávierka) and opening of the next year. All of it runs in one transaction:
/// lock periods → closing entries (710, 702) → create/find the next year → opening entry (701, 431)
/// → mark the year closed.
/// </summary>
public sealed class YearClosingService(
    IAccountingDb db,
    IAccountingCountryPack pack,
    FiscalYearService years,
    ReportService reports,
    JournalService journal,
    ITenantContext tenant,
    ICurrentUser user,
    IClock clock)
{
    public async Task<YearClosingPreviewDto> PreviewAsync(Guid fiscalYearId, CancellationToken ct)
    {
        var year = await years.LoadAsync(fiscalYearId, ct);
        var (plan, accounts) = await PlanAsync(year, ct);
        var next = await NextYearAsync(year, ct);
        var drafts = await db.JournalEntries.CountAsync(e => e.FiscalYearId == year.Id && e.Status == EntryStatus.Draft, ct);

        return new YearClosingPreviewDto(
            year.Id,
            plan.Profit,
            drafts,
            year.Periods.Count(p => p.Status == PeriodStatus.Open),
            next is not null,
            ClosingEntries(plan).Select(e => Preview(e.Description, e.Lines, accounts)).ToList(),
            Preview(OpeningDescription, plan.Opening, accounts));
    }

    public Task<YearClosingResultDto> CloseAsync(Guid fiscalYearId, CancellationToken ct) =>
        db.InTransactionAsync(async () =>
        {
            var year = await years.LoadAsync(fiscalYearId, ct);
            year.EnsureOpen();

            var previous = await db.FiscalYears.SingleOrDefaultAsync(y => y.EndDate == year.StartDate.AddDays(-1), ct);
            Guard.Against(previous is { Status: FiscalYearStatus.Open }, AccountingErrors.FiscalYear.PreviousNotClosed);

            var drafts = await db.JournalEntries.AnyAsync(e => e.FiscalYearId == year.Id && e.Status == EntryStatus.Draft, ct);
            Guard.Against(drafts, AccountingErrors.FiscalYear.HasDraftEntries);

            var (plan, accounts) = await PlanAsync(year, ct);
            year.LockAllPeriods();

            var userId = user.RequiredUserId;
            var now = clock.UtcNow;
            var reference = Reference(year.Id);
            var closingIds = new List<Guid>();
            await EnsureSeriesAsync(year, NumberSeries.ClosingDocumentType, ct);
            foreach (var (description, lines) in ClosingEntries(plan).Where(e => e.Lines.Count > 0))
            {
                var entry = JournalEntry.CreateSystem(tenant.RequiredCompanyId, year.Id, EntryKind.Closing,
                    NumberSeries.ClosingDocumentType, year.EndDate, description, ToInputs(lines, accounts), reference, userId, now);
                db.JournalEntries.Add(entry);
                await journal.PostEntryAsync(entry, ct);
                closingIds.Add(entry.Id);
            }

            // Next year: reuse it if it exists, otherwise create it with the chart carried forward.
            var next = await NextYearAsync(year, ct);
            if (next is null)
            {
                var (start, end) = year.NextRange();
                next = await years.CreateYearAsync(start, end, code: null, copyChartFrom: year.Id, ct);
                await db.SaveChangesAsync(ct);
            }

            Guard.Against(next.Status == FiscalYearStatus.Closed, AccountingErrors.FiscalYear.NextClosed);
            var nextAccounts = await EnsureAccountsAsync(next, plan.Opening.Select(l => l.AccountNumber), accounts, ct);

            Guid? openingId = null;
            if (plan.Opening.Count > 0)
            {
                await EnsureSeriesAsync(next, NumberSeries.OpeningDocumentType, ct);
                var opening = JournalEntry.CreateSystem(tenant.RequiredCompanyId, next.Id, EntryKind.Opening,
                    NumberSeries.OpeningDocumentType, next.StartDate, OpeningDescription,
                    ToInputs(plan.Opening, nextAccounts), reference, userId, now);
                db.JournalEntries.Add(opening);
                await journal.PostEntryAsync(opening, ct);
                openingId = opening.Id;
            }

            year.MarkClosed(userId, now);
            await db.SaveChangesAsync(ct);
            return new YearClosingResultDto(year.Id, next.Id, plan.Profit, closingIds, openingId);
        }, ct);

    /// <summary>
    /// Reopens a closed year: removes its closing entries and the opening entry they generated in the
    /// next year. Not allowed once the next year is closed.
    /// </summary>
    public Task<FiscalYearDto> ReopenAsync(Guid fiscalYearId, CancellationToken ct) =>
        db.InTransactionAsync(async () =>
        {
            var year = await years.LoadAsync(fiscalYearId, ct);
            Guard.Against(year.Status != FiscalYearStatus.Closed, AccountingErrors.FiscalYear.NotClosed);
            var next = await NextYearAsync(year, ct);
            Guard.Against(next is { Status: FiscalYearStatus.Closed }, AccountingErrors.FiscalYear.NextClosed);

            var reference = Reference(year.Id);
            var generated = await db.JournalEntries
                .Where(e => e.ExternalReference == reference && (e.Kind == EntryKind.Closing || e.Kind == EntryKind.Opening))
                .ToListAsync(ct);
            var ids = generated.Select(e => e.Id).ToList();
            db.JournalLines.RemoveRange(await db.JournalLines.Where(l => ids.Contains(l.JournalEntryId)).ToListAsync(ct));
            db.JournalEntries.RemoveRange(generated);

            year.Reopen();
            await db.SaveChangesAsync(ct);
            return year.ToDto();
        }, ct);

    private const string OpeningDescription = "Otvorenie účtov / Opening of accounts";

    private static IEnumerable<(string Description, IReadOnlyList<ClosingLine> Lines)> ClosingEntries(YearClosingPlan plan) =>
    [
        ("Uzávierka výsledkových účtov / Closing of income statement accounts", plan.ResultClosing),
        ("Prevod výsledku hospodárenia / Transfer of profit or loss", plan.ProfitTransfer),
        ("Uzávierka súvahových účtov / Closing of balance sheet accounts", plan.BalanceClosing),
    ];

    private static string Reference(Guid fiscalYearId) => $"closing:{fiscalYearId}";

    private async Task<(YearClosingPlan Plan, Dictionary<string, Account> Accounts)> PlanAsync(FiscalYear year, CancellationToken ct)
    {
        var accounts = await db.Accounts.AsNoTracking().Where(a => a.FiscalYearId == year.Id).ToDictionaryAsync(a => a.Number, ct);
        var missing = pack.ClosingAccounts.All.Where(n => !accounts.ContainsKey(n)).ToList();
        Guard.Against(missing.Count > 0, AccountingErrors.Account.ClosingAccountMissing,
            new Dictionary<string, object?> { ["accounts"] = missing });

        var balances = await reports.YearBalancesAsync(year.Id, ct);
        var plan = YearClosingPlan.Calculate(balances.Select(b => new AccountBalance(
            b.Key, accounts.TryGetValue(b.Key, out var a) ? a.Type : AccountType.Asset, b.Value)), pack.ClosingAccounts);
        return (plan, accounts);
    }

    private Task<FiscalYear?> NextYearAsync(FiscalYear year, CancellationToken ct) =>
        db.FiscalYears.Include(y => y.Periods).SingleOrDefaultAsync(y => y.StartDate == year.EndDate.AddDays(1), ct);

    /// <summary>Copies accounts that are missing in the next year (e.g. analytic accounts added after it was created).</summary>
    private async Task<Dictionary<string, Account>> EnsureAccountsAsync(
        FiscalYear next, IEnumerable<string> numbers, Dictionary<string, Account> source, CancellationToken ct)
    {
        var existing = await db.Accounts.Where(a => a.FiscalYearId == next.Id).ToDictionaryAsync(a => a.Number, ct);
        foreach (var number in numbers.Distinct())
        {
            if (!existing.ContainsKey(number))
            {
                var copy = source[number].CopyTo(next.Id);
                db.Accounts.Add(copy);
                existing[number] = copy;
            }
        }

        return existing;
    }

    private async Task EnsureSeriesAsync(FiscalYear year, string documentType, CancellationToken ct)
    {
        var exists = await db.NumberSeries.AnyAsync(s => s.FiscalYearId == year.Id && s.DocumentType == documentType, ct);
        if (!exists)
        {
            var defaults = pack.NumberSeries.Single(d => d.DocumentType == documentType);
            db.NumberSeries.Add(NumberSeries.Create(tenant.RequiredCompanyId, year.Id, documentType, defaults.Names,
                documentType + year.StartDate.ToString("yy", System.Globalization.CultureInfo.InvariantCulture)));
            await db.SaveChangesAsync(ct);
        }
    }

    private static IEnumerable<JournalLineInput> ToInputs(IEnumerable<ClosingLine> lines, Dictionary<string, Account> accounts) =>
        lines.Select(l => new JournalLineInput(accounts[l.AccountNumber].Id, l.AccountNumber, l.Debit, l.Credit, null));

    private static ClosingEntryPreview Preview(string description, IEnumerable<ClosingLine> lines, Dictionary<string, Account> accounts) =>
        new(description, lines.Select(l => new ClosingLineDto(l.AccountNumber,
            accounts.GetValueOrDefault(l.AccountNumber)?.Names.Get(Mapping.Language) ?? "", l.Debit, l.Credit)).ToList());
}
