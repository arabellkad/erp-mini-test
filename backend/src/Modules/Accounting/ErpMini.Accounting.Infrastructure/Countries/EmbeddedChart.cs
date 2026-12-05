using System.Text.Json;
using System.Text.Json.Serialization;
using ErpMini.Accounting.Domain.Accounts;

namespace ErpMini.Accounting.Infrastructure.Countries;

/// <summary>
/// Loads a country's chart of accounts from the embedded <c>Countries/&lt;CC&gt;/chart-of-accounts.json</c>.
/// Translations for more languages go into each account's <c>names</c>.
/// </summary>
internal static class EmbeddedChart
{
    public static IReadOnlyList<ChartTemplateAccount> Load(string country)
    {
        var name = $"{country}/chart-of-accounts.json";
        var resource = typeof(EmbeddedChart).Assembly.GetManifestResourceNames()
            .SingleOrDefault(n => n.Replace('\\', '/') == name)
            ?? throw new InvalidOperationException($"Embedded chart of accounts '{name}' not found.");
        using var stream = typeof(EmbeddedChart).Assembly.GetManifestResourceStream(resource)!;
        var file = JsonSerializer.Deserialize<ChartFile>(stream, Options)
            ?? throw new InvalidOperationException($"Embedded chart of accounts '{name}' is empty.");
        return file.Accounts
            .Select(a => new ChartTemplateAccount(a.Number, a.Type, a.TaxRelevant, new LocalizedText(a.Names)))
            .ToList();
    }

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private sealed record ChartFile(List<ChartAccount> Accounts);

    private sealed record ChartAccount(string Number, AccountType Type, bool? TaxRelevant, Dictionary<string, string> Names);
}
