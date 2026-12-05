using System.Net.Http.Headers;
using System.Net.Http.Json;
using ErpMini.Platform.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace ErpMini.Accounting.IntegrationTests;

/// <summary>Runs the all-in-one host against a throwaway PostgreSQL container.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:17").Build();

    public async Task InitializeAsync() => await _db.StartAsync();

    public string ConnectionString => _db.GetConnectionString();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await _db.DisposeAsync();
        await base.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:ErpDb", _db.GetConnectionString());
        builder.UseSetting("Jwt:SigningKey", "integration-tests-signing-key-0123456789abcdef");
        builder.UseSetting("Identity:AllowSelfRegistration", "true");
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Erp:Country", "SK");
    }

    /// <summary>Registers a new user with one company and returns a client scoped to it.</summary>
    public async Task<TenantClient> NewTenantAsync(string companyName)
    {
        var client = CreateClient();
        var email = $"{Guid.NewGuid():N}@example.com";
        var register = await client.PostAsJsonAsync("/api/auth/register",
            new { email, password = "Test12345", displayName = companyName });
        register.EnsureSuccessStatusCode();
        var auth = (await register.Content.ReadFromJsonAsync<AuthDto>())!;

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var company = (await (await client.PostAsJsonAsync("/api/companies", new { name = companyName }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<CompanyDto>())!;

        // The new company claim arrives with a refreshed access token.
        var refreshed = (await (await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = auth.RefreshToken }))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<AuthDto>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", refreshed.AccessToken);
        client.DefaultRequestHeaders.Add("X-Company-Id", company.Id.ToString());
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("sk");
        return new TenantClient(client, company.Id);
    }

    private sealed record AuthDto(string AccessToken, string RefreshToken);
}

public sealed record TenantClient(HttpClient Http, Guid CompanyId);

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
