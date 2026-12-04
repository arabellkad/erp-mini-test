using System.ComponentModel.DataAnnotations;

namespace ErpMini.Infrastructure.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required] public string Issuer { get; set; } = "erp-mini";
    [Required] public string Audience { get; set; } = "erp-mini";

    /// <summary>Symmetric signing key, at least 32 bytes. Must come from secrets in production.</summary>
    [Required, MinLength(32)] public string SigningKey { get; set; } = "";

    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 14;
}

public static class ErpClaims
{
    public const string Subject = "sub";
    public const string Email = "email";
    public const string Name = "name";

    /// <summary>One claim per company the user is a member of.</summary>
    public const string Company = "erp:company";
}
