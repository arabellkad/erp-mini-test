using ErpMini.SharedKernel;
using Microsoft.AspNetCore.Identity;

namespace ErpMini.Platform.Identity.Domain;

public sealed class AppUser : IdentityUser<Guid>
{
    public AppUser() => Id = Guid.CreateVersion7();

    public string DisplayName { get; set; } = "";
    public string PreferredLanguage { get; set; } = "sk";
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>A company / účtovná jednotka. This is the tenant.</summary>
public sealed class Company : Entity
{
    public required string Name { get; set; }
    public string? Ico { get; set; }
    public string? Dic { get; set; }
    public string? IcDph { get; set; }
    public string? Street { get; set; }
    public string? City { get; set; }
    public string? PostalCode { get; set; }
    public string Country { get; set; } = "SK";
    public string BaseCurrency { get; set; } = "EUR";
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>
/// Links a login to a company. Roles will hang off this record (MembershipRole), so one
/// login can have different roles in different companies.
/// </summary>
public sealed class CompanyMembership : Entity
{
    public required Guid UserId { get; init; }
    public required Guid CompanyId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class RefreshToken : Entity
{
    public required Guid UserId { get; init; }

    /// <summary>SHA-256 of the token; the token itself is never stored.</summary>
    public required string TokenHash { get; init; }

    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
    public DateTimeOffset? RevokedAt { get; set; }
    public Guid? ReplacedById { get; set; }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;
}
