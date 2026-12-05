using ErpMini.SharedKernel.Countries;

namespace ErpMini.Infrastructure.Countries;

/// <summary>Countries an instance can be installed for. Add a country here and its packs in the modules.</summary>
public static class CountryProfiles
{
    public const string ConfigurationKey = "Erp:Country";

    private static readonly IReadOnlyDictionary<string, ICountryProfile> All =
        new ICountryProfile[] { new SlovakiaProfile() }.ToDictionary(p => p.Code, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyCollection<string> Supported => All.Keys.ToList();

    public static ICountryProfile Resolve(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new InvalidOperationException(
                $"The instance country is not configured. Set '{ConfigurationKey}' (environment variable Erp__Country) " +
                $"to one of: {string.Join(", ", Supported)}.");
        }

        return All.TryGetValue(code.Trim(), out var profile)
            ? profile
            : throw new InvalidOperationException(
                $"Country '{code}' is not supported. Supported countries: {string.Join(", ", Supported)}.");
    }
}

public sealed class SlovakiaProfile : ICountryProfile
{
    public string Code => "SK";
    public string Language => "sk";
    public IReadOnlyList<string> Languages { get; } = ["sk", "en"];
    public string Currency => "EUR";
    public string TimeZone => "Europe/Bratislava";

    public IReadOnlyList<CompanyIdentifier> CompanyIdentifiers { get; } =
    [
        new("ico", @"^\d{8}$", "company.ico.invalid"),
        new("dic", @"^\d{10}$", "company.dic.invalid"),
        new("icDph", @"^SK\d{10}$", "company.icdph.invalid"),
    ];
}
