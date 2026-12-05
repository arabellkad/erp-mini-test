using ErpMini.Infrastructure.Web;
using ErpMini.Platform.Contracts;
using ErpMini.Platform.Identity.Domain;
using ErpMini.Platform.Identity.Persistence;
using ErpMini.Platform.Identity.Services;
using ErpMini.SharedKernel;
using ErpMini.SharedKernel.Countries;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ErpMini.Platform.Identity.Endpoints;

public sealed record RegisterRequest(string Email, string Password, string DisplayName, string? PreferredLanguage);
public sealed record LoginRequest(string Email, string Password);
public sealed record RefreshRequest(string RefreshToken);
public sealed record UserDto(Guid Id, string Email, string DisplayName, string PreferredLanguage);
public sealed record AuthResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    UserDto User);
public sealed record MeResponse(UserDto User, IReadOnlyList<CompanyDto> Companies);

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator(ICountryProfile country)
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8);
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.PreferredLanguage).Must(l => country.Languages.Contains(l!))
            .WithErrorCode("auth.language_not_supported").When(x => x.PreferredLanguage is not null);
    }
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty();
        RuleFor(x => x.Password).NotEmpty();
    }
}

internal static class AuthEndpoints
{
    private static readonly Error InvalidCredentials =
        new("auth.invalid_credentials", "Invalid email or password.", ErrorKind.Unauthorized);
    private static readonly Error RegistrationDisabled =
        new("auth.registration_disabled", "Self-registration is disabled.", ErrorKind.Forbidden);

    public static void Map(IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/register", RegisterAsync).Validate<RegisterRequest>().AllowAnonymous();
        group.MapPost("/login", LoginAsync).Validate<LoginRequest>().AllowAnonymous();
        group.MapPost("/refresh", async (RefreshRequest request, TokenService tokens, IdentityDb db, CancellationToken ct) =>
        {
            var pair = await tokens.RefreshAsync(request.RefreshToken, ct);
            var user = await db.Users.SingleAsync(u => u.Id == UserIdFromToken(pair.AccessToken), ct);
            return ToResponse(pair, user);
        }).AllowAnonymous();
        group.MapPost("/logout", async (RefreshRequest request, TokenService tokens, CancellationToken ct) =>
        {
            await tokens.RevokeAsync(request.RefreshToken, ct);
            return TypedResults.NoContent();
        }).AllowAnonymous();
        group.MapGet("/me", MeAsync).RequireAuthorization();
    }

    private static async Task<AuthResponse> RegisterAsync(
        RegisterRequest request,
        UserManager<AppUser> users,
        TokenService tokens,
        IOptions<IdentityModuleOptions> options,
        IClock clock,
        ICountryProfile country,
        CancellationToken ct)
    {
        Guard.Against(!options.Value.AllowSelfRegistration, RegistrationDisabled);

        var user = new AppUser
        {
            UserName = request.Email,
            Email = request.Email,
            DisplayName = request.DisplayName,
            PreferredLanguage = request.PreferredLanguage ?? country.Language,
            CreatedAt = clock.UtcNow,
        };
        var result = await users.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            var details = result.Errors.ToDictionary(e => e.Code, e => (object?)e.Description);
            var duplicate = result.Errors.Any(e => e.Code is "DuplicateUserName" or "DuplicateEmail");
            throw new DomainException(duplicate
                ? new Error("auth.email_taken", "An account with this email already exists.", ErrorKind.Conflict)
                : new Error("auth.password_too_weak", "The password does not meet the requirements."), details);
        }

        return ToResponse(await tokens.IssueAsync(user, ct), user);
    }

    private static async Task<AuthResponse> LoginAsync(
        LoginRequest request, UserManager<AppUser> users, TokenService tokens, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(request.Email);
        Guard.Against(user is null, InvalidCredentials);
        Guard.Against(await users.IsLockedOutAsync(user!),
            new Error("auth.locked_out", "Too many failed attempts. Try again later.", ErrorKind.Unauthorized));

        if (!await users.CheckPasswordAsync(user!, request.Password))
        {
            await users.AccessFailedAsync(user!);
            throw new DomainException(InvalidCredentials);
        }

        await users.ResetAccessFailedCountAsync(user!);
        return ToResponse(await tokens.IssueAsync(user!, ct), user!);
    }

    private static async Task<MeResponse> MeAsync(ICurrentUser currentUser, IdentityDb db, CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId;
        var user = await db.Users.SingleAsync(u => u.Id == userId, ct);
        var companies = await CompanyEndpoints.CompaniesOf(db, userId).ToListAsync(ct);
        return new MeResponse(ToDto(user), companies);
    }

    private static Guid UserIdFromToken(string accessToken) =>
        Guid.Parse(new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(accessToken).Subject);

    private static AuthResponse ToResponse(TokenPair pair, AppUser user) =>
        new(pair.AccessToken, pair.AccessTokenExpiresAt, pair.RefreshToken, pair.RefreshTokenExpiresAt, ToDto(user));

    private static UserDto ToDto(AppUser user) => new(user.Id, user.Email ?? "", user.DisplayName, user.PreferredLanguage);
}
