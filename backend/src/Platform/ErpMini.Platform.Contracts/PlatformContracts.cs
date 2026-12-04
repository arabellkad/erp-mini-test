namespace ErpMini.Platform.Contracts;

public sealed record CompanyDto(
    Guid Id,
    string Name,
    string? Ico,
    string? Dic,
    string? IcDph,
    string? Street,
    string? City,
    string? PostalCode,
    string Country,
    string BaseCurrency);

/// <summary>Published when a company (účtovná jednotka) is created.</summary>
public sealed record CompanyCreatedIntegrationEvent(Guid CompanyId, string Name, Guid CreatedByUserId);
