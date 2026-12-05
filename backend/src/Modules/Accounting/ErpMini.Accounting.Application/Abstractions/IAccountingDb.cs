using ErpMini.Accounting.Domain.Accounts;
using ErpMini.Accounting.Domain.FiscalYears;
using ErpMini.Accounting.Domain.Journal;
using ErpMini.Accounting.Domain.Templates;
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

/// <summary>The standard chart of accounts (účtová osnova) used for new fiscal years.</summary>
public interface IChartTemplate
{
    IReadOnlyList<ChartTemplateAccount> Accounts { get; }
}
