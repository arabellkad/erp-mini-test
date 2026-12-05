using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ErpMini.Accounting.Contracts;
using ErpMini.Accounting.Application.Abstractions;
using ErpMini.Accounting.Domain.Templates;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace ErpMini.Accounting.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class PostingTemplateTests(ApiFactory factory)
{
    private const string Base = "/api/accounting/posting-templates";

    private IAccountingCountryPack Pack => factory.Services.GetRequiredService<IAccountingCountryPack>();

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
            "Nájomné za kanceláriu", null, null, false, true,
            lines.Select(l => new PostingTemplateLineRequest(l.Account, l.Side, l.Amount, null)).ToList());

    [Fact]
    public async Task First_fiscal_year_brings_standard_templates_that_post_balanced_entries()
    {
        var (http, _) = await factory.NewTenantAsync("Predkontácie s.r.o.");
        (await Read<List<PostingTemplateDto>>(await http.GetAsync(Base))).ShouldBeEmpty();

        await Read<FiscalYearDto>(await http.PostAsJsonAsync("/api/accounting/fiscal-years",
            new CreateFiscalYearRequest(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null, null)));

        var templates = await Read<List<PostingTemplateDto>>(await http.GetAsync(Base));
        templates.Count.ShouldBe(Pack.PostingTemplates.Count);
        (await Read<List<PostingTemplateDto>>(await http.GetAsync($"{Base}?agenda=bank"))).ShouldAllBe(t => t.Agenda == "bank");

        var material = templates.Single(t => t.Code == "DF-MAT");
        material.Name.ShouldBe("Nákup materiálu na sklad");
        var applied = await Read<AppliedPostingTemplateDto>(await http.PostAsJsonAsync($"{Base}/{material.Id}/apply",
            new ApplyPostingTemplateRequest(1230, AmountIncludesVat: true, VatRate: null, Date: new DateOnly(2026, 2, 3))));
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
            .ShouldBe(Pack.PostingTemplates.Count);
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

    [Fact]
    public async Task Vat_follows_the_rate_kind_valid_on_the_entry_date()
    {
        var (http, _) = await factory.NewTenantAsync("Sadzby s.r.o.");
        await Read<FiscalYearDto>(await http.PostAsJsonAsync("/api/accounting/fiscal-years",
            new CreateFiscalYearRequest(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null, null)));
        var templates = await Read<List<PostingTemplateDto>>(await http.GetAsync(Base));
        var services = templates.Single(t => t.Code == "DF-SLU");
        services.VatKind.ShouldBe("standard");
        services.VatRate.ShouldBeNull();
        services.CurrentVatRate.ShouldBe(23);

        // An invoice dated before the 2025 rate change still gets 20 %.
        var old = await Read<AppliedPostingTemplateDto>(await http.PostAsJsonAsync($"{Base}/{services.Id}/apply",
            new ApplyPostingTemplateRequest(1000, AmountIncludesVat: false, VatRate: null, Date: new DateOnly(2024, 12, 31))));
        (old.VatRate, old.Vat).ShouldBe((20m, 200m));

        var rates = await Read<List<VatRateDto>>(await http.GetAsync("/api/accounting/vat-rates?date=2026-03-01"));
        rates.Select(r => (r.Kind, r.Rate)).ShouldBe([("standard", 23m), ("reduced", 19m), ("secondReduced", 5m), ("zero", 0m)]);

        var custom = await Read<PostingTemplateDto>(await http.PostAsJsonAsync(Base,
            Request("DF-7", ("518", "debit", "base"), ("343", "debit", "vat"), ("321", "credit", "total"))
                with { VatKind = "custom", VatRate = 7 }));
        (custom.VatKind, custom.VatRate, custom.CurrentVatRate).ShouldBe(("custom", 7m, 7m));

        var missingRate = await http.PostAsJsonAsync(Base,
            Request("DF-8", ("518", "debit", "base"), ("343", "debit", "vat"), ("321", "credit", "total")) with { VatKind = "custom" });
        (await missingRate.Content.ReadAsStringAsync()).ShouldContain("accounting.template.invalid_vat_rate");

        var reverseWithoutVat = await http.PostAsJsonAsync(Base,
            Request("DF-9", ("518", "debit", "total"), ("321", "credit", "total")) with { ReverseCharge = true });
        (await reverseWithoutVat.Content.ReadAsStringAsync()).ShouldContain("accounting.template.reverse_charge_without_vat");
    }

    [Fact]
    public async Task Reverse_charge_posts_vat_on_both_sides_of_343()
    {
        var (http, _) = await factory.NewTenantAsync("Prenesenie s.r.o.");
        await Read<FiscalYearDto>(await http.PostAsJsonAsync("/api/accounting/fiscal-years",
            new CreateFiscalYearRequest(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null, null)));
        var template = (await Read<List<PostingTemplateDto>>(await http.GetAsync(Base))).Single(t => t.Code == "DF-PDP");
        template.ReverseCharge.ShouldBeTrue();

        var applied = await Read<AppliedPostingTemplateDto>(await http.PostAsJsonAsync($"{Base}/{template.Id}/apply",
            new ApplyPostingTemplateRequest(1000, AmountIncludesVat: true, VatRate: null, Date: new DateOnly(2026, 4, 1))));
        applied.Lines.Select(l => (l.AccountNumber, l.Debit, l.Credit)).ShouldBe(
            [("518", 1000m, 0m), ("343", 230m, 0m), ("321", 0m, 1000m), ("343", 0m, 230m)]);

        var entry = await Read<JournalEntryDto>(await http.PostAsJsonAsync("/api/accounting/journal-entries/post",
            new JournalEntryRequest(applied.DocumentType!, new DateOnly(2026, 4, 1), new DateOnly(2026, 4, 1),
                applied.Description, null, applied.Lines)));
        entry.TotalDebit.ShouldBe(1230);
    }

    [Fact]
    public void Standard_templates_are_valid_unique_and_use_accounts_of_the_chart()
    {
        var chart = Pack.ChartOfAccounts.Select(a => a.Number).ToHashSet();
        var templates = Pack.PostingTemplates.Select(d => d.CreateFor(Guid.NewGuid())).ToList();

        templates.Select(t => t.Code).ShouldBeUnique();
        foreach (var template in templates)
        {
            template.Lines.ShouldAllBe(l => chart.Contains(l.AccountNumber), template.Code);
            var applied = template.Apply(1234.56m, amountIncludesVat: true, Pack.VatRates, new DateOnly(2026, 1, 1));
            applied.Lines.Where(l => l.Side == EntrySide.Debit).Sum(l => l.Amount)
                .ShouldBe(applied.Lines.Where(l => l.Side == EntrySide.Credit).Sum(l => l.Amount), template.Code);
        }
    }
}
