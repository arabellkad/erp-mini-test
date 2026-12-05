using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ErpMini.Accounting.Contracts;
using Shouldly;

namespace ErpMini.Accounting.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class NumberSeriesTests(ApiFactory factory)
{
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

    private static Task<HttpResponseMessage> Post(HttpClient http, DateOnly date) =>
        http.PostAsJsonAsync("/api/accounting/journal-entries/post", new JournalEntryRequest("ID", date, date, "Test", null,
            [new JournalLineRequest("518", 100, 0, null), new JournalLineRequest("321", 0, 100, null)]));

    [Fact]
    public async Task Numbers_only_increase_and_cannot_be_reset_into_used_numbers()
    {
        var (http, _) = await factory.NewTenantAsync("Číslovanie s.r.o.");
        var year = await Read<FiscalYearDto>(await http.PostAsJsonAsync("/api/accounting/fiscal-years",
            new CreateFiscalYearRequest(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null, null)));
        var seriesUrl = $"/api/accounting/fiscal-years/{year.Id}/number-series";

        (await Read<JournalEntryDto>(await Post(http, new DateOnly(2026, 3, 10)))).Number.ShouldBe("ID2600001");
        // An older document posted later still gets the next, higher number.
        (await Read<JournalEntryDto>(await Post(http, new DateOnly(2026, 1, 15)))).Number.ShouldBe("ID2600002");

        var series = (await Read<List<NumberSeriesDto>>(await http.GetAsync(seriesUrl))).Single(s => s.DocumentType == "ID");
        (series.LastNumber, series.NextNumber).ShouldBe((2, 3));

        var reset = await http.PutAsJsonAsync($"/api/accounting/number-series/{series.Id}",
            new UpdateNumberSeriesRequest(series.Names, series.Prefix, 1, series.Padding));
        reset.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ErrorCode(reset)).ShouldBe("accounting.number_series.number_already_used");

        var prefix = await http.PutAsJsonAsync($"/api/accounting/number-series/{series.Id}",
            new UpdateNumberSeriesRequest(series.Names, "X26", 3, series.Padding));
        (await ErrorCode(prefix)).ShouldBe("accounting.number_series.format_locked");

        var bank = (await Read<List<NumberSeriesDto>>(await http.GetAsync(seriesUrl))).Single(s => s.DocumentType == "BV");

        // A null or blank prefix is a validation error (400), not a server error, even with other series in the year.
        foreach (var json in new[] { "null", "\"\"", "\"  \"" })
        {
            var blank = await http.PutAsync($"/api/accounting/number-series/{bank.Id}", new StringContent(
                $$"""{"names":{"sk":"Banka"},"prefix":{{json}},"nextNumber":1,"padding":5}""",
                System.Text.Encoding.UTF8, "application/json"));
            blank.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await blank.Content.ReadAsStringAsync()).ShouldContain("accounting.number_series.invalid_prefix");
        }

        var blankCreate = await http.PostAsJsonAsync(seriesUrl, new CreateNumberSeriesRequest("XX", bank.Names, " ", null));
        blankCreate.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var shared = await http.PutAsJsonAsync($"/api/accounting/number-series/{bank.Id}",
            new UpdateNumberSeriesRequest(bank.Names, "ID26", 1, bank.Padding));
        (await ErrorCode(shared)).ShouldBe("accounting.number_series.prefix_in_use");

        var overlapping = await http.PutAsJsonAsync($"/api/accounting/number-series/{bank.Id}",
            new UpdateNumberSeriesRequest(bank.Names, "ID2", 1, bank.Padding));
        (await ErrorCode(overlapping)).ShouldBe("accounting.number_series.prefix_overlaps");

        await Read<NumberSeriesDto>(await http.PutAsJsonAsync($"/api/accounting/number-series/{series.Id}",
            new UpdateNumberSeriesRequest(series.Names, series.Prefix, 10, series.Padding)));
        (await Read<JournalEntryDto>(await Post(http, new DateOnly(2026, 2, 1)))).Number.ShouldBe("ID2600010");
    }

    [Fact]
    public async Task Concurrent_series_with_one_prefix_end_in_a_conflict_not_a_server_error()
    {
        var (http, _) = await factory.NewTenantAsync("Súbeh s.r.o.");
        var year = await Read<FiscalYearDto>(await http.PostAsJsonAsync("/api/accounting/fiscal-years",
            new CreateFiscalYearRequest(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null, null)));
        var url = $"/api/accounting/fiscal-years/{year.Id}/number-series";
        var names = new Dictionary<string, string> { ["sk"] = "Rad" };

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(i =>
            http.PostAsJsonAsync(url, new CreateNumberSeriesRequest($"X{i}", names, "SAME", null))));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        responses.Where(r => r.StatusCode != HttpStatusCode.Created).ShouldAllBe(r => r.StatusCode == HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Backfill_reads_ten_digit_numbers_of_series_with_padding_ten()
    {
        var (http, _) = await factory.NewTenantAsync("Desať číslic s.r.o.");
        var year = await Read<FiscalYearDto>(await http.PostAsJsonAsync("/api/accounting/fiscal-years",
            new CreateFiscalYearRequest(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null, null)));
        var series = await Read<NumberSeriesDto>(await http.PostAsJsonAsync($"/api/accounting/fiscal-years/{year.Id}/number-series",
            new CreateNumberSeriesRequest("TEN", new Dictionary<string, string> { ["sk"] = "Desať" }, null, 10)));
        var date = new DateOnly(2026, 2, 1);
        var entry = await Read<JournalEntryDto>(await http.PostAsJsonAsync("/api/accounting/journal-entries/post",
            new JournalEntryRequest("TEN", date, date, "Test", null,
                [new JournalLineRequest("518", 100, 0, null), new JournalLineRequest("321", 0, 100, null)])));
        entry.Number.ShouldBe("TEN260000000001");

        // As in a database before last_number existed, plus a later 10-digit number above the counter.
        await using var connection = new Npgsql.NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync();
        await using (var reset = new Npgsql.NpgsqlCommand(
            "UPDATE accounting.journal_entries SET number = 'TEN261234567890' WHERE id = @entry;" +
            "UPDATE accounting.number_series SET last_number = 0, next_number = 1 WHERE id = @series;", connection))
        {
            reset.Parameters.AddWithValue("entry", entry.Id);
            reset.Parameters.AddWithValue("series", series.Id);
            await reset.ExecuteNonQueryAsync();
        }

        await using (var backfill = new Npgsql.NpgsqlCommand(
            ErpMini.Accounting.Infrastructure.Persistence.Migrations.NumberSeriesLastNumberTenDigits.BackfillSql, connection))
        {
            await backfill.ExecuteNonQueryAsync();
        }

        var all = await Read<List<NumberSeriesDto>>(await http.GetAsync($"/api/accounting/fiscal-years/{year.Id}/number-series"));
        var repaired = all.Single(s => s.Id == series.Id);
        (repaired.LastNumber, repaired.NextNumber).ShouldBe((1234567890, 1234567891));

        // Series without documents keep their values.
        all.Where(s => s.Id != series.Id).ShouldAllBe(s => s.LastNumber == 0 && s.NextNumber == 1);
    }
}
