using ErpMini.Accounting.Application.Abstractions;
using ErpMini.Accounting.Infrastructure.Countries.SK;

namespace ErpMini.Accounting.Infrastructure.Countries;

/// <summary>The accounting packs of the supported countries (ADR 0005).</summary>
public static class AccountingCountryPacks
{
    /// <summary>
    /// The pack of <paramref name="country"/>. An instance whose country has no accounting pack cannot
    /// run the accounting module, so startup fails instead of silently using another country's rules.
    /// </summary>
    public static IAccountingCountryPack For(string country) => country.ToUpperInvariant() switch
    {
        "SK" => new SlovakAccountingPack(),
        _ => throw new NotSupportedException(
            $"The accounting module has no country pack for '{country}'. Supported countries: SK."),
    };
}
