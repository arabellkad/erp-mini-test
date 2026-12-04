using System.Net;
using System.Net.Http.Json;
using ErpMini.Accounting.Contracts;
using Shouldly;

namespace ErpMini.Accounting.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class TenancyTests(ApiFactory factory)
{
    [Fact]
    public async Task Companies_cannot_see_or_reach_each_others_data()
    {
        var a = await factory.NewTenantAsync("A s.r.o.");
        var b = await factory.NewTenantAsync("B s.r.o.");

        var yearA = (await (await a.Http.PostAsJsonAsync("/api/accounting/fiscal-years",
                new CreateFiscalYearRequest(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), null, null)))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<FiscalYearDto>())!;

        // B sees nothing of A's data, even by id.
        (await b.Http.GetFromJsonAsync<List<FiscalYearDto>>("/api/accounting/fiscal-years"))!.ShouldBeEmpty();
        (await b.Http.GetAsync($"/api/accounting/fiscal-years/{yearA.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await b.Http.GetFromJsonAsync<List<AccountDto>>($"/api/accounting/fiscal-years/{yearA.Id}/accounts"))!.ShouldBeEmpty();

        // B cannot switch to A's company: the token lists only B's memberships.
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/accounting/fiscal-years");
        request.Headers.Add("X-Company-Id", a.CompanyId.ToString());
        b.Http.DefaultRequestHeaders.Remove("X-Company-Id");
        (await b.Http.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Accounting_requires_authentication_and_a_company()
    {
        var anonymous = factory.CreateClient();
        (await anonymous.GetAsync("/api/accounting/fiscal-years")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var tenant = await factory.NewTenantAsync("C s.r.o.");
        tenant.Http.DefaultRequestHeaders.Remove("X-Company-Id");
        (await tenant.Http.GetAsync("/api/accounting/fiscal-years")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
