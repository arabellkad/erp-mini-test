namespace ErpMini.SharedKernel.Countries;

/// <summary>
/// A company identifier the country uses, e.g. IČO. <see cref="Field"/> names the company field
/// (<c>ico</c>, <c>dic</c>, <c>icDph</c>); <see cref="Check"/> is an optional checksum on top of the pattern.
/// </summary>
public sealed record CompanyIdentifier(string Field, string Pattern, string ErrorCode, Func<string, bool>? Check = null);

/// <summary>
/// The country an instance operates in (ADR 0005). Fixed at installation: it decides the UI
/// languages, the currency and the company identifiers. Modules add their own national rules in
/// country packs selected by <see cref="Code"/>.
/// </summary>
public interface ICountryProfile
{
    /// <summary>ISO 3166 code, e.g. <c>SK</c>.</summary>
    string Code { get; }

    /// <summary>The country's language (ISO 639-1), the default UI language.</summary>
    string Language { get; }

    /// <summary>UI languages: the country's language, then English.</summary>
    IReadOnlyList<string> Languages { get; }

    /// <summary>ISO 4217 currency of the books, e.g. <c>EUR</c>.</summary>
    string Currency { get; }

    /// <summary>IANA time zone, e.g. <c>Europe/Bratislava</c>.</summary>
    string TimeZone { get; }

    /// <summary>Identifiers a company of this country can have; other identifier fields stay empty.</summary>
    IReadOnlyList<CompanyIdentifier> CompanyIdentifiers { get; }
}
