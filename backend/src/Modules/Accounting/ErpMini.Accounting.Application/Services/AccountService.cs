using ErpMini.Accounting.Application.Abstractions;
using ErpMini.Accounting.Contracts;
using ErpMini.Accounting.Domain;
using ErpMini.Accounting.Domain.Accounts;
using ErpMini.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace ErpMini.Accounting.Application.Services;

public sealed class AccountService(IAccountingDb db, FiscalYearService years, ITenantContext tenant, IAccountingCountryPack pack)
{
    public async Task<IReadOnlyList<AccountDto>> ListAsync(Guid fiscalYearId, bool includeInactive, CancellationToken ct)
    {
        var accounts = await db.Accounts
            .Where(a => a.FiscalYearId == fiscalYearId && (includeInactive || a.IsActive))
            .OrderBy(a => a.Number)
            .ToListAsync(ct);
        var withAnalytics = await SyntheticWithAnalyticsAsync(fiscalYearId, ct);
        return accounts.Select(a => a.ToDto(IsPostable(a, withAnalytics))).ToList();
    }

    public ChartRulesDto ChartRules() =>
        new(pack.ChartRules.AllowedClasses.Order().ToList(), pack.ChartRules.SyntheticAccounts.ToCamel());

    public async Task<AccountDto> CreateAsync(Guid fiscalYearId, CreateAccountRequest request, CancellationToken ct)
    {
        var year = await years.LoadAsync(fiscalYearId, ct);
        year.EnsureOpen();

        var exists = await db.Accounts.AnyAsync(a => a.FiscalYearId == fiscalYearId && a.Number == request.Number, ct);
        Guard.Against(exists, AccountingErrors.Account.DuplicateNumber);

        var official = pack.ChartRules.EnsureAllowed(request.Number, pack.ChartOfAccounts);

        Account account;
        if (official is not null)
        {
            // A synthetic account of the official chart keeps the chart's type.
            account = Account.CreateSynthetic(tenant.RequiredCompanyId, fiscalYearId, request.Number,
                Mapping.ToLocalized(request.Names), official.Type, request.TaxRelevant ?? official.TaxRelevant);
        }
        else if (request.Number.Length == 3)
        {
            Guard.Against(!Mapping.TryParseAccountType(request.Type, out var type), AccountingErrors.Account.InvalidNumber
                .WithMessage("A custom synthetic account needs a type."));
            account = Account.CreateSynthetic(tenant.RequiredCompanyId, fiscalYearId, request.Number,
                Mapping.ToLocalized(request.Names), type, request.TaxRelevant);
        }
        else
        {
            var synthetic = await db.Accounts.SingleOrDefaultAsync(
                a => a.FiscalYearId == fiscalYearId && a.Number == request.Number.Substring(0, 3), ct)
                ?? throw new DomainException(AccountingErrors.Account.NotFound.WithMessage(
                    "The synthetic account (first three digits) does not exist."));
            account = synthetic.CreateAnalytic(request.Number, Mapping.ToLocalized(request.Names), request.TaxRelevant);
        }

        db.Accounts.Add(account);
        await db.SaveChangesAsync(ct);
        return account.ToDto(isPostable: account.IsActive);
    }

    public async Task<AccountDto> UpdateAsync(Guid id, UpdateAccountRequest request, CancellationToken ct)
    {
        var account = await LoadAsync(id, ct);
        (await years.LoadAsync(account.FiscalYearId, ct)).EnsureOpen();

        account.Update(Mapping.ToLocalized(request.Names), request.TaxRelevant);
        if (request.IsActive)
        {
            account.Activate();
        }
        else
        {
            account.Deactivate();
        }

        await db.SaveChangesAsync(ct);
        var withAnalytics = await SyntheticWithAnalyticsAsync(account.FiscalYearId, ct);
        return account.ToDto(IsPostable(account, withAnalytics));
    }

    /// <summary>Deletes an account that has no postings and no analytic accounts.</summary>
    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var account = await LoadAsync(id, ct);
        (await years.LoadAsync(account.FiscalYearId, ct)).EnsureOpen();

        var used = await db.JournalLines.AnyAsync(l => l.AccountId == id, ct);
        Guard.Against(used, AccountingErrors.Account.InUse);
        if (account.IsSynthetic)
        {
            var hasChildren = await db.Accounts.AnyAsync(a =>
                a.FiscalYearId == account.FiscalYearId && a.Number != account.Number && a.Number.StartsWith(account.Number), ct);
            Guard.Against(hasChildren, AccountingErrors.Account.InUse.WithMessage("Delete the analytic accounts first."));
        }

        db.Accounts.Remove(account);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Resolves line account numbers to accounts of the year and checks that each is active and
    /// postable (analytic, or synthetic without analytic accounts).
    /// </summary>
    internal async Task<Dictionary<string, Account>> ResolvePostableAsync(
        Guid fiscalYearId, IEnumerable<string> numbers, CancellationToken ct)
    {
        var distinct = numbers.Distinct().ToList();
        var accounts = await db.Accounts
            .Where(a => a.FiscalYearId == fiscalYearId && distinct.Contains(a.Number))
            .ToDictionaryAsync(a => a.Number, ct);
        var withAnalytics = await SyntheticWithAnalyticsAsync(fiscalYearId, ct);

        foreach (var number in distinct)
        {
            var details = new Dictionary<string, object?> { ["account"] = number };
            Guard.Against(!accounts.TryGetValue(number, out var account), AccountingErrors.Account.NotFound, details);
            Guard.Against(!account!.IsActive, AccountingErrors.Account.Inactive, details);
            Guard.Against(!IsPostable(account, withAnalytics), AccountingErrors.Account.NotPostable, details);
        }

        return accounts;
    }

    internal async Task<HashSet<string>> SyntheticWithAnalyticsAsync(Guid fiscalYearId, CancellationToken ct) =>
        (await db.Accounts
            .Where(a => a.FiscalYearId == fiscalYearId && a.Number.Length > 3)
            .Select(a => a.Number.Substring(0, 3))
            .Distinct()
            .ToListAsync(ct)).ToHashSet();

    private static bool IsPostable(Account account, HashSet<string> syntheticWithAnalytics) =>
        account.IsActive && !(account.IsSynthetic && syntheticWithAnalytics.Contains(account.Number));

    private async Task<Account> LoadAsync(Guid id, CancellationToken ct) =>
        await db.Accounts.SingleOrDefaultAsync(a => a.Id == id, ct)
        ?? throw new DomainException(AccountingErrors.Account.NotFound);
}
