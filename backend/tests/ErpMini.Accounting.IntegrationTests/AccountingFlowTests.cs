using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ErpMini.Accounting.Contracts;
using Shouldly;

namespace ErpMini.Accounting.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class AccountingFlowTests(ApiFactory factory)
{
    private static JournalEntryRequest Entry(string type, string date, string description, params (string Account, decimal Debit, decimal Credit)[] lines) =>
        new(type, DateOnly.Parse(date), DateOnly.Parse(date), description, null,
            lines.Select(l => new JournalLineRequest(l.Account, l.Debit, l.Credit, null)).ToList());

    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        }

        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<string> ErrorCode(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("code").GetString()!;
    }

    [Fact]
    public async Task Year_from_posting_to_closing_and_opening()
    {
        var (http, _) = await factory.NewTenantAsync("Flow s.r.o.");

        var year = await Read<FiscalYearDto>(await http.PostAsJsonAsync("/api/accounting/fiscal-years",
            new CreateFiscalYearRequest(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null, null)));
        year.Periods.Count.ShouldBe(12);

        await Read<AccountDto>(await http.PostAsJsonAsync($"/api/accounting/fiscal-years/{year.Id}/accounts",
            new CreateAccountRequest("221001", new Dictionary<string, string> { ["sk"] = "Banka" }, null, null)));

        async Task<JournalEntryDto> Post(JournalEntryRequest request) =>
            await Read<JournalEntryDto>(await http.PostAsJsonAsync("/api/accounting/journal-entries/post", request));

        var capital = await Post(Entry("ID", "2026-01-02", "Vklad", ("221001", 5000, 0), ("411", 0, 5000)));
        capital.Number.ShouldBe("ID2600001");
        await Post(Entry("OF", "2026-03-10", "Faktúra", ("311", 1200, 0), ("602", 0, 1000), ("343", 0, 200)));
        await Post(Entry("DF", "2026-04-10", "Nájom", ("518", 300, 0), ("321", 0, 300)));

        var unbalanced = await http.PostAsJsonAsync("/api/accounting/journal-entries/post",
            Entry("ID", "2026-04-10", "Chyba", ("518", 300, 0), ("321", 0, 299)));
        unbalanced.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await ErrorCode(unbalanced)).ShouldBe("accounting.entry.unbalanced");

        var trial = await Read<TrialBalanceDto>(await http.GetAsync($"/api/accounting/reports/trial-balance?fiscalYearId={year.Id}"));
        trial.Totals.TurnoverDebit.ShouldBe(6500);
        trial.Totals.TurnoverCredit.ShouldBe(6500);
        trial.Rows.Single(r => r.AccountNumber == "221").AccountName.ShouldBe("Bankové účty");

        var preview = await Read<YearClosingPreviewDto>(await http.GetAsync($"/api/accounting/fiscal-years/{year.Id}/closing/preview"));
        preview.Profit.ShouldBe(700);

        var closed = await Read<YearClosingResultDto>(await http.PostAsync($"/api/accounting/fiscal-years/{year.Id}/close", null));
        closed.Profit.ShouldBe(700);
        closed.OpeningEntryId.ShouldNotBeNull();

        // The closed year's number series cannot change any more.
        var closedSeries = (await Read<List<NumberSeriesDto>>(await http.GetAsync($"/api/accounting/fiscal-years/{year.Id}/number-series"))).First();
        var edit = await http.PutAsJsonAsync($"/api/accounting/number-series/{closedSeries.Id}",
            new UpdateNumberSeriesRequest(closedSeries.Names, closedSeries.Prefix, closedSeries.NextNumber + 5, closedSeries.Padding));
        edit.StatusCode.ShouldBe(System.Net.HttpStatusCode.Conflict);
        (await edit.Content.ReadAsStringAsync()).ShouldContain("accounting.fiscal_year.closed");

        // Closing balances of the old year = opening balances of the new one.
        var opening = await Read<TrialBalanceDto>(await http.GetAsync(
            $"/api/accounting/reports/trial-balance?fiscalYearId={closed.NextFiscalYearId}&level=analytic"));
        var openingNet = opening.Rows.ToDictionary(r => r.AccountNumber, r => r.OpeningDebit - r.OpeningCredit);
        openingNet.ShouldBe(new Dictionary<string, decimal>
        {
            ["221001"] = 5000, ["311"] = 1200, ["321"] = -300, ["343"] = -200, ["411"] = -5000, ["431"] = -700,
        }, ignoreOrder: true);

        var late = await http.PostAsJsonAsync("/api/accounting/journal-entries/post",
            Entry("ID", "2026-06-10", "Neskoro", ("518", 1, 0), ("321", 0, 1)));
        late.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ErrorCode(late)).ShouldBe("accounting.fiscal_year.closed");

        var reopened = await Read<FiscalYearDto>(await http.PostAsync($"/api/accounting/fiscal-years/{year.Id}/reopen", null));
        reopened.Status.ShouldBe("open");
        var afterReopen = await Read<TrialBalanceDto>(await http.GetAsync(
            $"/api/accounting/reports/trial-balance?fiscalYearId={closed.NextFiscalYearId}"));
        afterReopen.Rows.ShouldBeEmpty();
    }

    [Fact]
    public async Task Draft_can_be_edited_then_posted_and_reversed()
    {
        var (http, _) = await factory.NewTenantAsync("Draft s.r.o.");
        var year = await Read<FiscalYearDto>(await http.PostAsJsonAsync("/api/accounting/fiscal-years",
            new CreateFiscalYearRequest(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null, null)));

        var draft = await Read<JournalEntryDto>(await http.PostAsJsonAsync("/api/accounting/journal-entries",
            Entry("ID", "2026-02-01", "Rozpracované", ("518", 100, 0))));
        draft.Status.ShouldBe("draft");
        draft.Number.ShouldBeNull();

        await Read<JournalEntryDto>(await http.PutAsJsonAsync($"/api/accounting/journal-entries/{draft.Id}",
            Entry("ID", "2026-02-01", "Hotové", ("518", 100, 0), ("211", 0, 100))));
        var posted = await Read<JournalEntryDto>(await http.PostAsync($"/api/accounting/journal-entries/{draft.Id}/post", null));
        posted.Number.ShouldBe("ID2600001");

        var reversal = await Read<JournalEntryDto>(await http.PostAsJsonAsync(
            $"/api/accounting/journal-entries/{draft.Id}/reverse", new ReverseEntryRequest(null, null)));
        reversal.Kind.ShouldBe("reversal");
        reversal.TotalDebit.ShouldBe(-100);

        var card = await Read<AccountCardDto>(await http.GetAsync(
            $"/api/accounting/reports/account-card?fiscalYearId={year.Id}&accountNumber=518"));
        card.ClosingBalance.ShouldBe(0);
        card.TotalDebit.ShouldBe(0);
    }

    [Fact]
    public async Task Locked_period_rejects_postings()
    {
        var (http, _) = await factory.NewTenantAsync("Lock s.r.o.");
        var year = await Read<FiscalYearDto>(await http.PostAsJsonAsync("/api/accounting/fiscal-years",
            new CreateFiscalYearRequest(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null, null)));

        await Read<FiscalYearDto>(await http.PostAsync($"/api/accounting/fiscal-years/{year.Id}/periods/1/lock", null));

        var response = await http.PostAsJsonAsync("/api/accounting/journal-entries/post",
            Entry("ID", "2026-01-15", "Január", ("518", 10, 0), ("211", 0, 10)));
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ErrorCode(response)).ShouldBe("accounting.period.locked");
    }
}
