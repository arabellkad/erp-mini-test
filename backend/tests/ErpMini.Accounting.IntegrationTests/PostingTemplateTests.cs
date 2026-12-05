using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ErpMini.Accounting.Contracts;
using ErpMini.Accounting.Domain.Templates;
using Shouldly;

namespace ErpMini.Accounting.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class PostingTemplateTests(ApiFactory factory)
{
    private const string Base = "/api/accounting/posting-templates";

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

    private static PostingTemplateRequest Request(string code, params (string Account, string Side, string Amount)[] lines) =>
        new(code, new Dictionary<string, string> { ["sk"] = "Nájomné", ["en"] = "Rent" }, "purchaseInvoice", "DF",
            "Nájomné za kanceláriu", null, true,
            lines.Select(l => new PostingTemplateLineRequest(l.Account, l.Side, l.Amount, null)).ToList());

    [Fact]
    public async Task First_fiscal_year_brings_standard_templates_that_post_balanced_entries()
    {
        var (http, _) = await factory.NewTenantAsync("Predkontácie s.r.o.");
        (await Read<List<PostingTemplateDto>>(await http.GetAsync(Base))).ShouldBeEmpty();

        await Read<FiscalYearDto>(await http.PostAsJsonAsync("/api/accounting/fiscal-years",
            new CreateFiscalYearRequest(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null, null)));

        var templates = await Read<List<PostingTemplateDto>>(await http.GetAsync(Base));
        templates.Count.ShouldBe(StandardPostingTemplates.All.Count);
        (await Read<List<PostingTemplateDto>>(await http.GetAsync($"{Base}?agenda=bank"))).ShouldAllBe(t => t.Agenda == "bank");

        var material = templates.Single(t => t.Code == "DF-MAT");
        material.Name.ShouldBe("Nákup materiálu na sklad");
        var applied = await Read<AppliedPostingTemplateDto>(await http.PostAsJsonAsync($"{Base}/{material.Id}/apply",
            new ApplyPostingTemplateRequest(1230, AmountIncludesVat: true, VatRate: null)));
        applied.Base.ShouldBe(1000);
        applied.Vat.ShouldBe(230);
        applied.Lines.Select(l => (l.AccountNumber, l.Debit, l.Credit)).ShouldBe(
            [("112", 1000m, 0m), ("343", 230m, 0m), ("321", 0m, 1230m)]);

        var entry = await Read<JournalEntryDto>(await http.PostAsJsonAsync("/api/accounting/journal-entries/post",
            new JournalEntryRequest(applied.DocumentType!, new DateOnly(2026, 2, 3), new DateOnly(2026, 2, 3),
                applied.Description, null, applied.Lines)));
        entry.Number.ShouldBe("DF2600001");
        entry.TotalDebit.ShouldBe(1230);

        // Adding the standard set again adds nothing.
        (await Read<List<PostingTemplateDto>>(await http.PostAsync($"{Base}/standard", null))).Count
            .ShouldBe(StandardPostingTemplates.All.Count);
    }

    [Fact]
    public async Task Custom_templates_are_validated_and_editable()
    {
        var (http, _) = await factory.NewTenantAsync("Vlastné s.r.o.");
        await Read<FiscalYearDto>(await http.PostAsJsonAsync("/api/accounting/fiscal-years",
            new CreateFiscalYearRequest(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null, null)));

        var created = await Read<PostingTemplateDto>(await http.PostAsJsonAsync(Base,
            Request("DF-NAJ", ("518", "debit", "total"), ("321", "credit", "total"))));
        created.Lines.Count.ShouldBe(2);

        var duplicate = await http.PostAsJsonAsync(Base, Request("df-naj", ("518", "debit", "total"), ("321", "credit", "total")));
        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ErrorCode(duplicate)).ShouldBe("accounting.template.duplicate_code");

        var unknown = await http.PostAsJsonAsync(Base, Request("X1", ("999", "debit", "total"), ("321", "credit", "total")));
        (await ErrorCode(unknown)).ShouldBe("accounting.account.not_found");

        var unbalanced = await http.PostAsJsonAsync(Base, Request("X2", ("518", "debit", "total"), ("518", "debit", "total"), ("321", "credit", "total")));
        (await ErrorCode(unbalanced)).ShouldBe("accounting.template.unbalanced");

        var updated = await Read<PostingTemplateDto>(await http.PutAsJsonAsync($"{Base}/{created.Id}",
            Request("DF-NAJ", ("518", "debit", "total"), ("321", "credit", "total"), ("395", "debit", "manual")) with { IsActive = false }));
        updated.Lines.Count.ShouldBe(3);
        updated.IsActive.ShouldBeFalse();
        (await Read<List<PostingTemplateDto>>(await http.GetAsync(Base))).ShouldNotContain(t => t.Id == created.Id);

        var inactive = await http.PostAsJsonAsync($"{Base}/{created.Id}/apply", new ApplyPostingTemplateRequest(100, true, null));
        (await ErrorCode(inactive)).ShouldBe("accounting.template.inactive");

        (await http.DeleteAsync($"{Base}/{created.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await http.GetAsync($"{Base}/{created.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Templates_belong_to_one_company()
    {
        var (a, _) = await factory.NewTenantAsync("A s.r.o.");
        var (b, _) = await factory.NewTenantAsync("B s.r.o.");
        await Read<FiscalYearDto>(await a.PostAsJsonAsync("/api/accounting/fiscal-years",
            new CreateFiscalYearRequest(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null, null)));
        var templateOfA = (await Read<List<PostingTemplateDto>>(await a.GetAsync(Base))).First();

        (await Read<List<PostingTemplateDto>>(await b.GetAsync(Base))).ShouldBeEmpty();
        (await b.GetAsync($"{Base}/{templateOfA.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await b.PostAsJsonAsync($"{Base}/{templateOfA.Id}/apply", new ApplyPostingTemplateRequest(100, true, null)))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
