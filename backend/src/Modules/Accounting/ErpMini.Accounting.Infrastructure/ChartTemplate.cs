using System.Text.Json;
using System.Text.Json.Serialization;
using ErpMini.Accounting.Application.Abstractions;
using ErpMini.Accounting.Domain.Accounts;

namespace ErpMini.Accounting.Infrastructure;

/// <summary>
/// The standard Slovak účtová osnova (synthetic accounts), loaded from the embedded
/// <c>Seed/chart-of-accounts.json</c>. Translations for more languages go into each account's <c>names</c>.
/// </summary>
public sealed class EmbeddedChartTemplate : IChartTemplate
{
    private static readonly Lazy<IReadOnlyList<ChartTemplateAccount>> Loaded = new(Load);

    public IReadOnlyList<ChartTemplateAccount> Accounts => Loaded.Value;

    private static IReadOnlyList<ChartTemplateAccount> Load()
    {
        using var stream = typeof(EmbeddedChartTemplate).Assembly.GetManifestResourceStream("chart-of-accounts.json")
            ?? throw new InvalidOperationException("Embedded chart of accounts not found.");
        var file = JsonSerializer.Deserialize<TemplateFile>(stream, Options)
            ?? throw new InvalidOperationException("Embedded chart of accounts is empty.");
        return file.Accounts
            .Select(a => new ChartTemplateAccount(a.Number, a.Type, a.TaxRelevant, new LocalizedText(a.Names)))
            .ToList();
    }

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private sealed record TemplateFile(List<TemplateAccount> Accounts);

    private sealed record TemplateAccount(string Number, AccountType Type, bool? TaxRelevant, Dictionary<string, string> Names);
}
