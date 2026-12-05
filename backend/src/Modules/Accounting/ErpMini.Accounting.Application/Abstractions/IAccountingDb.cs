using ErpMini.Accounting.Domain.Accounts;
using ErpMini.Accounting.Domain.Closing;
using ErpMini.Accounting.Domain.FiscalYears;
using ErpMini.Accounting.Domain.Journal;
using ErpMini.Accounting.Domain.Templates;
using ErpMini.Accounting.Domain.Tax;
using Microsoft.EntityFrameworkCore;

namespace ErpMini.Accounting.Application.Abstractions;

/// <summary>The accounting module's persistence, as the application layer sees it.</summary>
public interface IAccountingDb
{
    DbSet<FiscalYear> FiscalYears { get; }
    DbSet<Account> Accounts { get; }
    DbSet<NumberSeries> NumberSeries { get; }
    DbSet<JournalEntry> JournalEntries { get; }
    DbSet<JournalLine> JournalLines { get; }
    DbSet<PostingTemplate> PostingTemplates { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Runs <paramref name="work"/> in one database transaction.</summary>
    Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken = default);
}

/// <summary>
/// The country-specific part of accounting (ADR 0005): the standard chart of accounts, closing
/// accounts, document series, predkontácie and VAT rates. The instance uses the pack of its country.
/// </summary>
public interface IAccountingCountryPack
{
    /// <summary>ISO 3166-1 alpha-2 code of the country.</summary>
    string Country { get; }

    /// <summary>The standard chart of accounts (účtová osnova) used for new fiscal years.</summary>
    IReadOnlyList<ChartTemplateAccount> ChartOfAccounts { get; }

    /// <summary>Which accounts a company may add to its chart.</summary>
    ChartRules ChartRules { get; }

    ClosingAccounts ClosingAccounts { get; }

    /// <summary>The longest allowed fiscal year in months.</summary>
    int MaxFiscalYearMonths { get; }

    /// <summary>The document series of a new company's first fiscal year (includes the closing and opening series).</summary>
    IReadOnlyList<NumberSeriesDefinition> NumberSeries { get; }

    IReadOnlyList<StandardPostingTemplate> PostingTemplates { get; }

    VatRateTable VatRates { get; }
}
