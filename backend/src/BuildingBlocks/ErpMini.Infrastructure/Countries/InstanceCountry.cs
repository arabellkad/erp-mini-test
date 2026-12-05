using ErpMini.Infrastructure.Persistence;
using ErpMini.SharedKernel.Countries;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace ErpMini.Infrastructure.Countries;

/// <summary>What <c>GET /api/instance</c> tells clients about the instance.</summary>
public sealed record InstanceDto(
    string Country,
    string DefaultLanguage,
    IReadOnlyList<string> Languages,
    string Currency,
    string TimeZone,
    IReadOnlyList<string> CompanyIdentifiers);

public static class InstanceCountry
{
    /// <summary>
    /// Records the configured country in <c>platform.instance</c> on the first start and refuses to
    /// start when a later configuration names another country (ADR 0005). Every host calls this,
    /// whether or not it runs migrations.
    /// </summary>
    public static async Task EnsureInstanceCountryAsync(this WebApplication app, CancellationToken ct = default)
    {
        var profile = app.Services.GetRequiredService<ICountryProfile>();
        var connectionString = app.Configuration.GetConnectionString(DatabaseExtensions.ConnectionStringName)
            ?? throw new InvalidOperationException("Connection string 'ErpDb' is missing.");
        await EnsureAsync(connectionString, profile.Code, ct);
    }

    public static async Task EnsureAsync(string connectionString, string country, CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        // Several hosts may start at once; the advisory lock serializes the first-start insert.
        const string Sql = """
            SELECT pg_advisory_xact_lock(hashtext('erp.instance'));
            CREATE SCHEMA IF NOT EXISTS platform;
            CREATE TABLE IF NOT EXISTS platform.instance (
                id integer PRIMARY KEY DEFAULT 1 CHECK (id = 1),
                country varchar(2) NOT NULL,
                created_at timestamptz NOT NULL DEFAULT now());
            INSERT INTO platform.instance (id, country) VALUES (1, @country) ON CONFLICT (id) DO NOTHING;
            """;
        await using (var command = new NpgsqlCommand(Sql, connection, transaction))
        {
            command.Parameters.AddWithValue("country", country.ToUpperInvariant());
            await command.ExecuteNonQueryAsync(ct);
        }

        await using var select = new NpgsqlCommand("SELECT country FROM platform.instance WHERE id = 1", connection, transaction);
        var stored = (string?)await select.ExecuteScalarAsync(ct);
        await transaction.CommitAsync(ct);

        if (!string.Equals(stored, country, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"This database belongs to a {stored} instance, but the configuration says {country.ToUpperInvariant()}. " +
                "The country of an instance cannot change; correct the configuration or use another database.");
        }
    }

    /// <summary><c>GET /health</c> and <c>GET /api/instance</c>, both anonymous.</summary>
    public static IEndpointRouteBuilder MapErpPlatformEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous().ExcludeFromDescription();
        routes.MapGet("/api/instance", (ICountryProfile p) => new InstanceDto(
                p.Code, p.Language, p.Languages, p.Currency, p.TimeZone, p.CompanyIdentifiers.Select(i => i.Field).ToList()))
            .AllowAnonymous().WithTags("Instance");
        return routes;
    }
}
