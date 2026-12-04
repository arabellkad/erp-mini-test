using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using ErpMini.Infrastructure.Auth;
using ErpMini.Platform.Identity.Domain;
using ErpMini.Platform.Identity.Persistence;
using ErpMini.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace ErpMini.Platform.Identity.Services;

public sealed record TokenPair(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt);

public sealed class TokenService(IdentityDb db, IOptions<JwtOptions> options, IClock clock)
{
    public static readonly Error InvalidRefreshToken =
        new("auth.invalid_refresh_token", "The refresh token is invalid or expired.", ErrorKind.Unauthorized);

    private readonly JwtOptions _jwt = options.Value;

    /// <summary>Issues an access token (with current company memberships) and a new refresh token.</summary>
    public async Task<TokenPair> IssueAsync(AppUser user, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var refresh = CreateRefreshToken(user.Id, now, out var refreshValue);
        db.RefreshTokens.Add(refresh);
        await db.SaveChangesAsync(ct);

        var (access, accessExpires) = await CreateAccessTokenAsync(user, now, ct);
        return new TokenPair(access, accessExpires, refreshValue, refresh.ExpiresAt);
    }

    /// <summary>Rotates a refresh token: the old one is revoked and a new pair is issued.</summary>
    public async Task<TokenPair> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var hash = Hash(refreshToken);
        var existing = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        Guard.Against(existing is null || !existing.IsActive(now), InvalidRefreshToken);

        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == existing!.UserId, ct);
        Guard.Against(user is null || (user.LockoutEnd is { } end && end > now), InvalidRefreshToken);

        var replacement = CreateRefreshToken(user!.Id, now, out var refreshValue);
        existing!.RevokedAt = now;
        existing.ReplacedById = replacement.Id;
        db.RefreshTokens.Add(replacement);
        await db.SaveChangesAsync(ct);

        var (access, accessExpires) = await CreateAccessTokenAsync(user, now, ct);
        return new TokenPair(access, accessExpires, refreshValue, replacement.ExpiresAt);
    }

    public async Task RevokeAsync(string refreshToken, CancellationToken ct)
    {
        var hash = Hash(refreshToken);
        var existing = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (existing is { RevokedAt: null })
        {
            existing.RevokedAt = clock.UtcNow;
            await db.SaveChangesAsync(ct);
        }
    }

    private async Task<(string Token, DateTimeOffset ExpiresAt)> CreateAccessTokenAsync(
        AppUser user, DateTimeOffset now, CancellationToken ct)
    {
        var companyIds = await db.CompanyMemberships
            .Where(m => m.UserId == user.Id)
            .Select(m => m.CompanyId)
            .ToListAsync(ct);

        var claims = new List<Claim>
        {
            new(ErpClaims.Subject, user.Id.ToString()),
            new(ErpClaims.Email, user.Email ?? ""),
            new(ErpClaims.Name, user.DisplayName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };
        claims.AddRange(companyIds.Select(id => new Claim(ErpClaims.Company, id.ToString())));

        var expires = now.AddMinutes(_jwt.AccessTokenMinutes);
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.SigningKey)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            _jwt.Issuer, _jwt.Audience, claims, now.UtcDateTime, expires.UtcDateTime, credentials);
        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }

    private RefreshToken CreateRefreshToken(Guid userId, DateTimeOffset now, out string value)
    {
        value = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        return new RefreshToken
        {
            UserId = userId,
            TokenHash = Hash(value),
            CreatedAt = now,
            ExpiresAt = now.AddDays(_jwt.RefreshTokenDays),
        };
    }

    private static string Hash(string value) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
