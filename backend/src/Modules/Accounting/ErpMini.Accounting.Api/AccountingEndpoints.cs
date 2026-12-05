using ErpMini.Accounting.Application.Services;
using ErpMini.Accounting.Contracts;
using ErpMini.Infrastructure.Auth;
using ErpMini.Infrastructure.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace ErpMini.Accounting.Api;

internal static class AccountingEndpoints
{
    public static void Map(IEndpointRouteBuilder routes)
    {
        var api = routes.MapGroup("/api/accounting").RequireAuthorization();
        MapFiscalYears(api.MapGroup("/fiscal-years").WithTags("Accounting: fiscal years"));
        MapAccounts(api.MapGroup("/accounts").WithTags("Accounting: chart of accounts"));
        MapNumberSeries(api.MapGroup("/number-series").WithTags("Accounting: number series"));
        MapPostingTemplates(api.MapGroup("/posting-templates").WithTags("Accounting: posting templates"));
        api.MapGet("/chart-rules", (AccountService s) => s.ChartRules())
            .WithTags("Accounting: chart of accounts").RequirePermission(AccountingPermissions.View);
        api.MapGet("/vat-rates", (DateOnly? date, PostingTemplateService s) => s.VatRates(date))
            .WithTags("Accounting: posting templates").RequirePermission(AccountingPermissions.View);
        MapJournal(api.MapGroup("/journal-entries").WithTags("Accounting: journal"));
        MapReports(api.MapGroup("/reports").WithTags("Accounting: reports"));
    }

    private static void MapFiscalYears(RouteGroupBuilder g)
    {
        g.MapGet("/", (FiscalYearService s, CancellationToken ct) => s.ListAsync(ct))
            .RequirePermission(AccountingPermissions.View);
        g.MapGet("/{id:guid}", (Guid id, FiscalYearService s, CancellationToken ct) => s.GetAsync(id, ct))
            .RequirePermission(AccountingPermissions.View);
        g.MapPost("/", async (CreateFiscalYearRequest request, FiscalYearService s, CancellationToken ct) =>
            {
                var year = await s.CreateAsync(request, ct);
                return TypedResults.Created($"/api/accounting/fiscal-years/{year.Id}", year);
            })
            .Validate<CreateFiscalYearRequest>().RequirePermission(AccountingPermissions.ManageFiscalYears);

        g.MapPost("/{id:guid}/periods/{period:int}/lock", (Guid id, int period, FiscalYearService s, CancellationToken ct) =>
            s.LockPeriodAsync(id, period, locked: true, ct)).RequirePermission(AccountingPermissions.LockPeriods);
        g.MapPost("/{id:guid}/periods/{period:int}/unlock", (Guid id, int period, FiscalYearService s, CancellationToken ct) =>
            s.LockPeriodAsync(id, period, locked: false, ct)).RequirePermission(AccountingPermissions.LockPeriods);

        g.MapGet("/{id:guid}/closing/preview", (Guid id, YearClosingService s, CancellationToken ct) => s.PreviewAsync(id, ct))
            .RequirePermission(AccountingPermissions.CloseYear);
        g.MapPost("/{id:guid}/close", (Guid id, YearClosingService s, CancellationToken ct) => s.CloseAsync(id, ct))
            .RequirePermission(AccountingPermissions.CloseYear);
        g.MapPost("/{id:guid}/reopen", (Guid id, YearClosingService s, CancellationToken ct) => s.ReopenAsync(id, ct))
            .RequirePermission(AccountingPermissions.CloseYear);

        g.MapGet("/{id:guid}/accounts", (Guid id, bool? includeInactive, AccountService s, CancellationToken ct) =>
            s.ListAsync(id, includeInactive ?? false, ct)).RequirePermission(AccountingPermissions.View);
        g.MapPost("/{id:guid}/accounts", async (Guid id, CreateAccountRequest request, AccountService s, CancellationToken ct) =>
            {
                var account = await s.CreateAsync(id, request, ct);
                return TypedResults.Created($"/api/accounting/accounts/{account.Id}", account);
            })
            .Validate<CreateAccountRequest>().RequirePermission(AccountingPermissions.ManageChart);

        g.MapGet("/{id:guid}/number-series", (Guid id, NumberSeriesService s, CancellationToken ct) => s.ListAsync(id, ct))
            .RequirePermission(AccountingPermissions.View);
        g.MapPost("/{id:guid}/number-series", async (Guid id, CreateNumberSeriesRequest request, NumberSeriesService s, CancellationToken ct) =>
            {
                var series = await s.CreateAsync(id, request, ct);
                return TypedResults.Created($"/api/accounting/number-series/{series.Id}", series);
            })
            .Validate<CreateNumberSeriesRequest>().RequirePermission(AccountingPermissions.ManageFiscalYears);
    }

    private static void MapAccounts(RouteGroupBuilder g)
    {
        g.MapPut("/{id:guid}", (Guid id, UpdateAccountRequest request, AccountService s, CancellationToken ct) =>
            s.UpdateAsync(id, request, ct)).Validate<UpdateAccountRequest>().RequirePermission(AccountingPermissions.ManageChart);
        g.MapDelete("/{id:guid}", async (Guid id, AccountService s, CancellationToken ct) =>
        {
            await s.DeleteAsync(id, ct);
            return TypedResults.NoContent();
        }).RequirePermission(AccountingPermissions.ManageChart);
    }

    private static void MapNumberSeries(RouteGroupBuilder g)
    {
        g.MapPut("/{id:guid}", (Guid id, UpdateNumberSeriesRequest request, NumberSeriesService s, CancellationToken ct) =>
                s.UpdateAsync(id, request, ct))
            .Validate<UpdateNumberSeriesRequest>().RequirePermission(AccountingPermissions.ManageFiscalYears);
    }

    private static void MapPostingTemplates(RouteGroupBuilder g)
    {
        g.MapGet("/", (string? agenda, bool? includeInactive, PostingTemplateService s, CancellationToken ct) =>
            s.ListAsync(agenda, includeInactive ?? false, ct)).RequirePermission(AccountingPermissions.View);
        g.MapGet("/{id:guid}", (Guid id, PostingTemplateService s, CancellationToken ct) => s.GetAsync(id, ct))
            .RequirePermission(AccountingPermissions.View);
        g.MapPost("/", async (PostingTemplateRequest request, PostingTemplateService s, CancellationToken ct) =>
            {
                var template = await s.CreateAsync(request, ct);
                return TypedResults.Created($"/api/accounting/posting-templates/{template.Id}", template);
            })
            .Validate<PostingTemplateRequest>().RequirePermission(AccountingPermissions.ManageTemplates);
        g.MapPut("/{id:guid}", (Guid id, PostingTemplateRequest request, PostingTemplateService s, CancellationToken ct) =>
            s.UpdateAsync(id, request, ct)).Validate<PostingTemplateRequest>().RequirePermission(AccountingPermissions.ManageTemplates);
        g.MapDelete("/{id:guid}", async (Guid id, PostingTemplateService s, CancellationToken ct) =>
        {
            await s.DeleteAsync(id, ct);
            return TypedResults.NoContent();
        }).RequirePermission(AccountingPermissions.ManageTemplates);
        g.MapPost("/standard", (PostingTemplateService s, CancellationToken ct) => s.AddStandardAsync(ct))
            .RequirePermission(AccountingPermissions.ManageTemplates);
        g.MapPost("/{id:guid}/apply", (Guid id, ApplyPostingTemplateRequest request, PostingTemplateService s, CancellationToken ct) =>
            s.ApplyAsync(id, request, ct)).Validate<ApplyPostingTemplateRequest>().RequirePermission(AccountingPermissions.EditJournal);
    }

    private static void MapJournal(RouteGroupBuilder g)
    {
        g.MapGet("/", ([AsParameters] JournalQuery query, JournalService s, CancellationToken ct) => s.ListAsync(query, ct))
            .RequirePermission(AccountingPermissions.View);
        g.MapGet("/{id:guid}", (Guid id, JournalService s, CancellationToken ct) => s.GetAsync(id, ct))
            .RequirePermission(AccountingPermissions.View);

        g.MapPost("/", async (JournalEntryRequest request, JournalService s, CancellationToken ct) =>
            {
                var entry = await s.CreateDraftAsync(request, ct);
                return TypedResults.Created($"/api/accounting/journal-entries/{entry.Id}", entry);
            })
            .Validate<JournalEntryRequest>().RequirePermission(AccountingPermissions.EditJournal);
        g.MapPut("/{id:guid}", (Guid id, JournalEntryRequest request, JournalService s, CancellationToken ct) =>
            s.UpdateDraftAsync(id, request, ct)).Validate<JournalEntryRequest>().RequirePermission(AccountingPermissions.EditJournal);
        g.MapDelete("/{id:guid}", async (Guid id, JournalService s, CancellationToken ct) =>
        {
            await s.DeleteDraftAsync(id, ct);
            return TypedResults.NoContent();
        }).RequirePermission(AccountingPermissions.EditJournal);

        g.MapPost("/{id:guid}/post", (Guid id, JournalService s, CancellationToken ct) => s.PostAsync(id, ct))
            .RequirePermission(AccountingPermissions.PostJournal);
        g.MapPost("/post", async (JournalEntryRequest request, JournalService s, CancellationToken ct) =>
            {
                var entry = await s.PostAsync(request, ct);
                return TypedResults.Created($"/api/accounting/journal-entries/{entry.Id}", entry);
            })
            .Validate<JournalEntryRequest>().RequirePermission(AccountingPermissions.PostJournal);
        g.MapPost("/{id:guid}/reverse", (Guid id, ReverseEntryRequest request, JournalService s, CancellationToken ct) =>
            s.ReverseAsync(id, request, ct)).Validate<ReverseEntryRequest>().RequirePermission(AccountingPermissions.PostJournal);
    }

    private static void MapReports(RouteGroupBuilder g)
    {
        g.MapGet("/trial-balance", async ([AsParameters] TrialBalanceQuery query, string? format, ReportService s, CancellationToken ct) =>
        {
            var report = await s.TrialBalanceAsync(query, ct);
            return IsCsv(format)
                ? Csv.File("trialBalance", null,
                    ["account", "name", "openingDebit", "openingCredit", "turnoverDebit", "turnoverCredit", "closingDebit", "closingCredit"],
                    report.Rows.Append(report.Totals).Select(r => new object?[]
                        { r.AccountNumber, r.AccountName, r.OpeningDebit, r.OpeningCredit, r.TurnoverDebit, r.TurnoverCredit, r.ClosingDebit, r.ClosingCredit }))
                : Results.Ok(report);
        }).RequirePermission(AccountingPermissions.View).Produces<TrialBalanceDto>();

        g.MapGet("/general-ledger", async (Guid fiscalYearId, int? fromPeriod, int? toPeriod, bool? includeClosing, string? format,
            ReportService s, CancellationToken ct) =>
        {
            var report = await s.GeneralLedgerAsync(fiscalYearId, fromPeriod, toPeriod, includeClosing ?? false, ct);
            return IsCsv(format)
                ? Csv.File("generalLedger", null,
                    ["account", "name", "period", "debit", "credit", "balance"],
                    report.Accounts.SelectMany(a => a.Periods.Select(p => new object?[]
                        { a.AccountNumber, a.AccountName, p.Period, p.Debit, p.Credit, p.Balance })))
                : Results.Ok(report);
        }).RequirePermission(AccountingPermissions.View).Produces<GeneralLedgerDto>();

        g.MapGet("/account-card", async (Guid fiscalYearId, string accountNumber, DateOnly? from, DateOnly? to, bool? includeClosing,
            string? format, ReportService s, CancellationToken ct) =>
        {
            var report = await s.AccountCardAsync(fiscalYearId, accountNumber, from, to, includeClosing ?? false, ct);
            return IsCsv(format)
                ? Csv.File("accountCard", accountNumber,
                    ["date", "document", "account", "description", "text", "debit", "credit", "balance"],
                    report.Lines.Select(l => new object?[]
                        { l.AccountingDate, l.Number, l.AccountNumber, l.Description, l.Text, l.Debit, l.Credit, l.Balance }))
                : Results.Ok(report);
        }).RequirePermission(AccountingPermissions.View).Produces<AccountCardDto>();

        g.MapGet("/journal", async (Guid fiscalYearId, DateOnly? from, DateOnly? to, string? format, ReportService s, CancellationToken ct) =>
        {
            var report = await s.JournalAsync(fiscalYearId, from, to, ct);
            return IsCsv(format)
                ? Csv.File("journal", null,
                    ["date", "document", "type", "description", "line", "account", "accountName", "debit", "credit", "text"],
                    report.Lines.Select(l => new object?[]
                        { l.AccountingDate, l.Number, l.DocumentType, l.Description, l.LineNo, l.AccountNumber, l.AccountName, l.Debit, l.Credit, l.Text }))
                : Results.Ok(report);
        }).RequirePermission(AccountingPermissions.View).Produces<JournalReportDto>();
    }

    private static bool IsCsv(string? format) => string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase);
}
