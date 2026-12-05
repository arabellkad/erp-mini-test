namespace ErpMini.Accounting.Contracts;

// ---------- Fiscal years ----------

public sealed record AccountingPeriodDto(int Number, DateOnly StartDate, DateOnly EndDate, string Status);

public sealed record FiscalYearDto(
    Guid Id,
    string Code,
    DateOnly StartDate,
    DateOnly EndDate,
    string Status,
    DateTimeOffset? ClosedAt,
    IReadOnlyList<AccountingPeriodDto> Periods);

/// <summary>
/// Creates a fiscal year. The chart of accounts is copied from <see cref="CopyChartFromFiscalYearId"/>,
/// or else from the latest earlier fiscal year, or else from the standard template.
/// </summary>
public sealed record CreateFiscalYearRequest(
    DateOnly StartDate,
    DateOnly EndDate,
    string? Code,
    Guid? CopyChartFromFiscalYearId);

// ---------- Chart of accounts ----------

public sealed record AccountDto(
    Guid Id,
    string Number,
    string SyntheticNumber,
    int AccountClass,
    string Name,
    IReadOnlyDictionary<string, string> Names,
    string Type,
    bool IsSynthetic,
    bool? TaxRelevant,
    bool IsActive,
    bool IsPostable);

/// <summary>
/// Adds an account. A 4–9 digit number creates an analytic account under its synthetic account;
/// a 3-digit number that is not in the chart yet creates a custom synthetic account (e.g. off-balance
/// 75x–79x or internal classes 8 and 9), which needs <see cref="Type"/>.
/// </summary>
/// <summary>
/// The country's rules for a company's chart of accounts. <see cref="AllowedClasses"/> are the account
/// classes accounts may belong to; <see cref="SyntheticAccounts"/> is <c>chartOnly</c> (only synthetic
/// accounts of the official chart) or <c>withinChartGroups</c> (own synthetic accounts inside a chart group).
/// </summary>
public sealed record ChartRulesDto(IReadOnlyList<int> AllowedClasses, string SyntheticAccounts);

public sealed record CreateAccountRequest(
    string Number,
    IReadOnlyDictionary<string, string> Names,
    string? Type,
    bool? TaxRelevant);

public sealed record UpdateAccountRequest(
    IReadOnlyDictionary<string, string> Names,
    bool? TaxRelevant,
    bool IsActive);

// ---------- Number series ----------

/// <summary>
/// Číselný rad. <see cref="LastNumber"/> is the highest number already given to a document (0: none);
/// <see cref="NextNumber"/> must stay above it, and the prefix and padding are fixed once it is not 0.
/// </summary>
public sealed record NumberSeriesDto(
    Guid Id,
    string DocumentType,
    string Name,
    IReadOnlyDictionary<string, string> Names,
    string Prefix,
    int NextNumber,
    int LastNumber,
    int Padding,
    string NextPreview);

public sealed record CreateNumberSeriesRequest(
    string DocumentType,
    IReadOnlyDictionary<string, string> Names,
    string? Prefix,
    int? Padding);

public sealed record UpdateNumberSeriesRequest(
    IReadOnlyDictionary<string, string> Names,
    string Prefix,
    int NextNumber,
    int Padding);

// ---------- Journal ----------

/// <summary>A journal line addressed by account number; exactly one of Debit (MD) / Credit (D) is non-zero.</summary>
public sealed record JournalLineRequest(string AccountNumber, decimal Debit, decimal Credit, string? Text);

public sealed record JournalEntryRequest(
    string DocumentType,
    DateOnly DocumentDate,
    DateOnly AccountingDate,
    string Description,
    string? ExternalReference,
    IReadOnlyList<JournalLineRequest> Lines);

public sealed record ReverseEntryRequest(DateOnly? AccountingDate, string? Description);

public sealed record JournalLineDto(
    Guid Id,
    int LineNo,
    Guid AccountId,
    string AccountNumber,
    string AccountName,
    decimal Debit,
    decimal Credit,
    string? Text);

public sealed record JournalEntryDto(
    Guid Id,
    Guid FiscalYearId,
    string DocumentType,
    string? Number,
    DateOnly DocumentDate,
    DateOnly AccountingDate,
    string Description,
    string Status,
    string Kind,
    Guid? ReversalOfId,
    Guid? ReversedById,
    string? ExternalReference,
    decimal TotalDebit,
    decimal TotalCredit,
    Guid CreatedBy,
    DateTimeOffset CreatedAt,
    Guid? PostedBy,
    DateTimeOffset? PostedAt,
    IReadOnlyList<JournalLineDto> Lines);

public sealed record JournalEntrySummaryDto(
    Guid Id,
    string DocumentType,
    string? Number,
    DateOnly DocumentDate,
    DateOnly AccountingDate,
    string Description,
    string Status,
    string Kind,
    decimal TotalDebit,
    bool IsReversed);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

// ---------- Posting templates (predkontácie) ----------

/// <summary>
/// A template line. <see cref="Side"/> is <c>debit</c> (MD) or <c>credit</c> (D); <see cref="Amount"/> is
/// <c>total</c>, <c>base</c>, <c>vat</c> or <c>manual</c>.
/// </summary>
public sealed record PostingTemplateLineDto(int LineNo, string AccountNumber, string Side, string Amount, string? Text);

/// <summary>
/// Predkontácia. <see cref="Agenda"/> is <c>general</c>, <c>purchaseInvoice</c>, <c>salesInvoice</c>, <c>bank</c> or <c>cash</c>.
/// <see cref="VatKind"/> is <c>standard</c>, <c>reduced</c>, <c>secondReduced</c>, <c>zero</c> or <c>custom</c>
/// (null: no VAT); <see cref="VatRate"/> is the percentage of a custom rate. <see cref="CurrentVatRate"/> is the
/// rate that applies today. <see cref="ReverseCharge"/>: prenesenie daňovej povinnosti.
/// </summary>
public sealed record PostingTemplateDto(
    Guid Id,
    string Code,
    string Name,
    IReadOnlyDictionary<string, string> Names,
    string Agenda,
    string? DocumentType,
    string? Description,
    string? VatKind,
    decimal? VatRate,
    bool ReverseCharge,
    decimal? CurrentVatRate,
    bool IsActive,
    IReadOnlyList<PostingTemplateLineDto> Lines);

public sealed record PostingTemplateLineRequest(string AccountNumber, string Side, string Amount, string? Text);

public sealed record PostingTemplateRequest(
    string Code,
    IReadOnlyDictionary<string, string> Names,
    string Agenda,
    string? DocumentType,
    string? Description,
    string? VatKind,
    decimal? VatRate,
    bool ReverseCharge,
    bool IsActive,
    IReadOnlyList<PostingTemplateLineRequest> Lines);

/// <summary>
/// Applies a template to a document amount: the total with VAT when <see cref="AmountIncludesVat"/>,
/// else the base (with reverse charge the amount is always the base). The VAT rate is the one of the
/// template's kind valid on <see cref="Date"/> (default: today); <see cref="VatRate"/> overrides it for
/// this document.
/// </summary>
public sealed record ApplyPostingTemplateRequest(decimal Amount, bool AmountIncludesVat, decimal? VatRate, DateOnly? Date = null);

/// <summary>A VAT rate of the instance's country. <see cref="Kind"/> as in <see cref="PostingTemplateDto.VatKind"/>.</summary>
public sealed record VatRateDto(string Kind, decimal Rate, DateOnly? ValidFrom, DateOnly? ValidTo);

/// <summary>
/// Journal lines produced by a template. Manual lines have zero on both sides and are completed by
/// the user. <see cref="Description"/> is the template's default entry description, or its name.
/// </summary>
public sealed record AppliedPostingTemplateDto(
    Guid TemplateId,
    string Code,
    string? DocumentType,
    string Description,
    decimal? VatRate,
    decimal Base,
    decimal Vat,
    decimal Total,
    IReadOnlyList<JournalLineRequest> Lines);

// ---------- Reports ----------

public sealed record TrialBalanceRow(
    string AccountNumber,
    string AccountName,
    string Type,
    decimal OpeningDebit,
    decimal OpeningCredit,
    decimal TurnoverDebit,
    decimal TurnoverCredit,
    decimal ClosingDebit,
    decimal ClosingCredit);

/// <summary>Obratová predvaha.</summary>
public sealed record TrialBalanceDto(
    Guid FiscalYearId,
    int FromPeriod,
    int ToPeriod,
    string Level,
    IReadOnlyList<TrialBalanceRow> Rows,
    TrialBalanceRow Totals);

public sealed record GeneralLedgerPeriod(int Period, decimal Debit, decimal Credit, decimal Balance);

public sealed record GeneralLedgerAccount(
    string AccountNumber,
    string AccountName,
    decimal OpeningBalance,
    IReadOnlyList<GeneralLedgerPeriod> Periods,
    decimal TotalDebit,
    decimal TotalCredit,
    decimal ClosingBalance);

/// <summary>Hlavná kniha: synthetic accounts with monthly turnovers.</summary>
public sealed record GeneralLedgerDto(Guid FiscalYearId, int FromPeriod, int ToPeriod, IReadOnlyList<GeneralLedgerAccount> Accounts);

public sealed record AccountCardLine(
    DateOnly AccountingDate,
    Guid EntryId,
    string? Number,
    string DocumentType,
    string AccountNumber,
    string Description,
    string? Text,
    decimal Debit,
    decimal Credit,
    decimal Balance);

/// <summary>Karta účtu: all postings of an account (a synthetic number includes its analytic accounts).</summary>
public sealed record AccountCardDto(
    string AccountNumber,
    string AccountName,
    DateOnly From,
    DateOnly To,
    decimal OpeningBalance,
    IReadOnlyList<AccountCardLine> Lines,
    decimal TotalDebit,
    decimal TotalCredit,
    decimal ClosingBalance);

public sealed record JournalReportLine(
    DateOnly AccountingDate,
    Guid EntryId,
    string? Number,
    string DocumentType,
    string Description,
    int LineNo,
    string AccountNumber,
    string AccountName,
    decimal Debit,
    decimal Credit,
    string? Text);

/// <summary>Účtovný denník: posted entries in chronological order.</summary>
public sealed record JournalReportDto(DateOnly From, DateOnly To, IReadOnlyList<JournalReportLine> Lines, decimal TotalDebit, decimal TotalCredit);

// ---------- Year closing ----------

public sealed record ClosingLineDto(string AccountNumber, string AccountName, decimal Debit, decimal Credit);

public sealed record ClosingEntryPreview(string Description, IReadOnlyList<ClosingLineDto> Lines);

public sealed record YearClosingPreviewDto(
    Guid FiscalYearId,
    decimal Profit,
    int DraftEntries,
    int OpenPeriods,
    bool NextYearExists,
    IReadOnlyList<ClosingEntryPreview> ClosingEntries,
    ClosingEntryPreview OpeningEntry);

public sealed record YearClosingResultDto(
    Guid FiscalYearId,
    Guid NextFiscalYearId,
    decimal Profit,
    IReadOnlyList<Guid> ClosingEntryIds,
    Guid? OpeningEntryId);
