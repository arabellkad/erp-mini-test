using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ErpMini.Infrastructure.Countries;
using Shouldly;

namespace ErpMini.Accounting.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class InstanceTests(ApiFactory factory)
{
    [Fact]
    public async Task Instance_endpoint_describes_the_configured_country_without_login()
    {
        var instance = (await factory.CreateClient().GetFromJsonAsync<InstanceDto>("/api/instance"))!;

        instance.Country.ShouldBe("SK");
        instance.DefaultLanguage.ShouldBe("sk");
        instance.Languages.ShouldBe(["sk", "en"]);
        instance.Currency.ShouldBe("EUR");
    }

    [Fact]
    public async Task Database_recorded_for_one_country_refuses_another()
    {
        factory.CreateClient(); // ensures the host has started and recorded SK

        await InstanceCountry.EnsureAsync(factory.ConnectionString, "SK");
        var error = await Should.ThrowAsync<InvalidOperationException>(() => InstanceCountry.EnsureAsync(factory.ConnectionString, "CZ"));
        error.Message.ShouldContain("SK");
    }

    [Fact]
    public async Task Company_identifiers_follow_the_country()
    {
        var (http, _) = await factory.NewTenantAsync("Identifikátory s.r.o.");

        var ok = await http.PostAsJsonAsync("/api/companies", new { name = "OK s.r.o.", ico = "12345678", icDph = "sk1234567890" });
        ok.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await ok.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("icDph").GetString().ShouldBe("SK1234567890");

        var badIco = await http.PostAsJsonAsync("/api/companies", new { name = "Zlé IČO s.r.o.", ico = "123" });
        badIco.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var otherCountry = await http.PostAsJsonAsync("/api/companies", new { name = "Česká s.r.o.", country = "CZ" });
        otherCountry.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await otherCountry.Content.ReadAsStringAsync()).ShouldContain("company.country_mismatch");
    }
}
