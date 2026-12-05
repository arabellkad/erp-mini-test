using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ErpMini.Accounting.Contracts;
using Shouldly;

namespace ErpMini.Accounting.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class ChartOfAccountsTests(ApiFactory factory)
{
    [Fact]
    public async Task Slovak_company_adds_analytic_accounts_but_no_own_synthetic_or_internal_accounts()
    {
        var (http, _) = await factory.NewTenantAsync("Rozvrh s.r.o.");
        var year = (await (await http.PostAsJsonAsync("/api/accounting/fiscal-years",
                new CreateFiscalYearRequest(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null, null)))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<FiscalYearDto>())!;
        var url = $"/api/accounting/fiscal-years/{year.Id}/accounts";
        var names = new Dictionary<string, string> { ["sk"] = "Vlastný účet" };

        async Task<string> Rejected(string number, string? type = null)
        {
            var response = await http.PostAsJsonAsync(url, new CreateAccountRequest(number, names, type, null));
            response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return doc.RootElement.GetProperty("code").GetString()!;
        }

        (await Rejected("899", "expense")).ShouldBe("accounting.account.class_not_allowed");
        (await Rejected("901", "asset")).ShouldBe("accounting.account.class_not_allowed");
        (await Rejected("519", "expense")).ShouldBe("accounting.account.synthetic_not_in_chart");

        var rules = (await http.GetFromJsonAsync<ChartRulesDto>("/api/accounting/chart-rules"))!;
        rules.AllowedClasses.ShouldBe([0, 1, 2, 3, 4, 5, 6, 7]);
        rules.SyntheticAccounts.ShouldBe("chartOnly");

        var analytic = await http.PostAsJsonAsync(url, new CreateAccountRequest("518100", names, null, null));
        analytic.StatusCode.ShouldBe(HttpStatusCode.Created);
    }
}
