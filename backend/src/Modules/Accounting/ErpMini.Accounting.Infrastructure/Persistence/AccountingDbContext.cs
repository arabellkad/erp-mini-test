using System.Text.Json;
using ErpMini.Accounting.Application.Abstractions;
using ErpMini.Accounting.Domain.Accounts;
using ErpMini.Accounting.Domain.FiscalYears;
using ErpMini.Accounting.Domain.Journal;
using ErpMini.Accounting.Domain.Templates;
using ErpMini.Infrastructure.Persistence;
using ErpMini.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ErpMini.Accounting.Infrastructure.Persistence;

public sealed class AccountingDbContext(DbContextOptions<AccountingDbContext> options, ITenantContext tenant)
    : ModuleDbContext(options, tenant), IAccountingDb
{
    public const string SchemaName = "accounting";

    protected override string Schema => SchemaName;

    public DbSet<FiscalYear> FiscalYears => Set<FiscalYear>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<NumberSeries> NumberSeries => Set<NumberSeries>();
    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();
    public DbSet<JournalLine> JournalLines => Set<JournalLine>();
    public DbSet<PostingTemplate> PostingTemplates => Set<PostingTemplate>();

    public async Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken = default)
    {
        if (Database.CurrentTransaction is not null)
        {
            return await work();
        }

        await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
        var result = await work();
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    protected override void ConfigureModule(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FiscalYear>(ConfigureFiscalYear);
        modelBuilder.Entity<AccountingPeriod>(ConfigurePeriod);
        modelBuilder.Entity<Account>(ConfigureAccount);
        modelBuilder.Entity<NumberSeries>(ConfigureNumberSeries);
        modelBuilder.Entity<JournalEntry>(ConfigureEntry);
        modelBuilder.Entity<JournalLine>(ConfigureLine);
        modelBuilder.Entity<PostingTemplate>(ConfigureTemplate);
        modelBuilder.Entity<PostingTemplateLine>(ConfigureTemplateLine);
    }

    private static void ConfigureFiscalYear(EntityTypeBuilder<FiscalYear> b)
    {
        b.ToTable("fiscal_years");
        b.Property(x => x.Code).HasMaxLength(20);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => new { x.CompanyId, x.StartDate }).IsUnique();
        b.HasMany(x => x.Periods).WithOne().HasForeignKey(p => p.FiscalYearId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Periods).HasField("_periods").UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigurePeriod(EntityTypeBuilder<AccountingPeriod> b)
    {
        b.ToTable("accounting_periods");
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => new { x.FiscalYearId, x.Number }).IsUnique();
    }

    private static void ConfigureAccount(EntityTypeBuilder<Account> b)
    {
        b.ToTable("accounts");
        b.Property(x => x.Number).HasMaxLength(9);
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Names).HasColumnType("jsonb").HasConversion(LocalizedTextConverter, LocalizedTextComparer);
        b.HasIndex(x => new { x.FiscalYearId, x.Number }).IsUnique();
        b.HasOne<FiscalYear>().WithMany().HasForeignKey(x => x.FiscalYearId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureNumberSeries(EntityTypeBuilder<NumberSeries> b)
    {
        b.ToTable("number_series");
        b.Property(x => x.DocumentType).HasMaxLength(10);
        b.Property(x => x.Prefix).HasMaxLength(20);
        b.Property(x => x.Names).HasColumnType("jsonb").HasConversion(LocalizedTextConverter, LocalizedTextComparer);
        b.Property(x => x.Version).IsRowVersion();
        b.HasIndex(x => new { x.FiscalYearId, x.DocumentType }).IsUnique();
        b.HasIndex(x => new { x.FiscalYearId, x.Prefix }).IsUnique();
        b.HasOne<FiscalYear>().WithMany().HasForeignKey(x => x.FiscalYearId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureEntry(EntityTypeBuilder<JournalEntry> b)
    {
        b.ToTable("journal_entries");
        b.Property(x => x.DocumentType).HasMaxLength(10);
        b.Property(x => x.Number).HasMaxLength(30);
        b.Property(x => x.Description).HasMaxLength(500);
        b.Property(x => x.ExternalReference).HasMaxLength(200);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Version).IsRowVersion();
        b.HasIndex(x => new { x.FiscalYearId, x.AccountingDate });
        b.HasIndex(x => new { x.FiscalYearId, x.Number }).IsUnique().HasFilter("number IS NOT NULL");
        b.HasIndex(x => x.ExternalReference);
        b.HasOne<FiscalYear>().WithMany().HasForeignKey(x => x.FiscalYearId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.JournalEntryId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Lines).HasField("_lines").UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigureLine(EntityTypeBuilder<JournalLine> b)
    {
        b.ToTable("journal_lines");
        b.Property(x => x.AccountNumber).HasMaxLength(9);
        b.Property(x => x.Debit).HasPrecision(18, 2);
        b.Property(x => x.Credit).HasPrecision(18, 2);
        b.Property(x => x.Text).HasMaxLength(500);
        b.HasIndex(x => x.AccountNumber);
        b.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureTemplate(EntityTypeBuilder<PostingTemplate> b)
    {
        b.ToTable("posting_templates");
        b.Property(x => x.Code).HasMaxLength(15);
        b.Property(x => x.Names).HasColumnType("jsonb").HasConversion(LocalizedTextConverter, LocalizedTextComparer);
        b.Property(x => x.Agenda).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.DocumentType).HasMaxLength(10);
        b.Property(x => x.Description).HasMaxLength(500);
        b.Property(x => x.VatKind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.VatRate).HasPrecision(5, 2);
        b.Ignore(x => x.Vat);
        b.Property(x => x.Version).IsRowVersion();
        b.HasIndex(x => new { x.CompanyId, x.Code }).IsUnique();
        b.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.PostingTemplateId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Lines).HasField("_lines").UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigureTemplateLine(EntityTypeBuilder<PostingTemplateLine> b)
    {
        b.ToTable("posting_template_lines");
        b.Property(x => x.AccountNumber).HasMaxLength(9);
        b.Property(x => x.Side).HasConversion<string>().HasMaxLength(10);
        b.Property(x => x.Amount).HasConversion<string>().HasMaxLength(10);
        b.Property(x => x.Text).HasMaxLength(500);
    }

    private static readonly Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<LocalizedText, string> LocalizedTextConverter =
        new(v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
            v => new LocalizedText(JsonSerializer.Deserialize<Dictionary<string, string>>(v, (JsonSerializerOptions?)null) ?? new()));

    private static readonly ValueComparer<LocalizedText> LocalizedTextComparer = new(
        (a, b) => a!.Count == b!.Count && a.All(kv => b.ContainsKey(kv.Key) && b[kv.Key] == kv.Value),
        v => v.Aggregate(0, (hash, kv) => HashCode.Combine(hash, kv.Key.ToLowerInvariant(), kv.Value)),
        v => new LocalizedText(v));
}
