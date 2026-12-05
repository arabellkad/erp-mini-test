using ErpMini.Infrastructure.Auth;
using ErpMini.Infrastructure.Web;
using ErpMini.Platform.Contracts;
using ErpMini.Platform.Identity.Domain;
using ErpMini.Platform.Identity.Persistence;
using System.Text.RegularExpressions;
using ErpMini.SharedKernel;
using ErpMini.SharedKernel.Countries;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace ErpMini.Platform.Identity.Endpoints;

public sealed record CompanyRequest(
    string Name,
    string? Ico,
    string? Dic,
    string? IcDph,
    string? Street,
    string? City,
    string? PostalCode,
    string? Country);

/// <summary>
/// Company identifiers follow the instance country (ADR 0005): each identifier the country uses is
/// checked against its pattern and checksum; identifiers the country does not use must stay empty.
/// </summary>
public sealed class CompanyRequestValidator : AbstractValidator<CompanyRequest>
{
    public CompanyRequestValidator(ICountryProfile country)
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        Identifier(country, "ico", x => x.Ico);
        Identifier(country, "dic", x => x.Dic);
        Identifier(country, "icDph", x => x.IcDph);
        RuleFor(x => x.Street).MaximumLength(200);
        RuleFor(x => x.City).MaximumLength(100);
        RuleFor(x => x.PostalCode).MaximumLength(10);
        RuleFor(x => x.Country).Must(c => string.Equals(c, country.Code, StringComparison.OrdinalIgnoreCase))
            .WithErrorCode("company.country_mismatch").When(x => x.Country is not null);
    }

    private void Identifier(ICountryProfile country, string field, System.Linq.Expressions.Expression<Func<CompanyRequest, string?>> value)
    {
        var rule = country.CompanyIdentifiers.SingleOrDefault(i => i.Field == field);
        if (rule is null)
        {
            RuleFor(value).Empty().WithErrorCode($"company.{field.ToLowerInvariant()}.not_used");
            return;
        }

        var pattern = new Regex(rule.Pattern, RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        RuleFor(value)
            .Must(v => pattern.IsMatch(v!.Trim()) && (rule.Check is null || rule.Check(v.Trim())))
            .WithErrorCode(rule.ErrorCode)
            .When(x => !string.IsNullOrWhiteSpace(value.Compile()(x)));
    }
}

public static class PlatformPermissions
{
    public const string ManageCompany = "platform.company.manage";
}

internal static class CompanyEndpoints
{
    public static void Map(IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/companies").WithTags("Companies").RequireAuthorization();

        group.MapGet("/", (ICurrentUser user, IdentityDb db, CancellationToken ct) =>
            CompaniesOf(db, user.RequiredUserId).ToListAsync(ct));

        // Any signed-in user can create a company and becomes its first member.
        // The client must refresh its access token to get the new company claim.
        group.MapPost("/", async (CompanyRequest request, ICurrentUser user, IdentityDb db, IClock clock, ICountryProfile country, CancellationToken ct) =>
        {
            var company = new Company { Name = request.Name, CreatedAt = clock.UtcNow, BaseCurrency = country.Currency };
            Apply(company, request, country);
            db.Companies.Add(company);
            db.CompanyMemberships.Add(new CompanyMembership
            {
                UserId = user.RequiredUserId,
                CompanyId = company.Id,
                CreatedAt = clock.UtcNow,
            });
            await db.SaveChangesAsync(ct);
            return TypedResults.Created($"/api/companies/{company.Id}", ToDto(company));
        }).Validate<CompanyRequest>();

        // Updating requires the company to be the active tenant, so the membership check applies.
        group.MapPut("/current", async (CompanyRequest request, ITenantContext tenant, IdentityDb db, ICountryProfile country, CancellationToken ct) =>
        {
            var companyId = tenant.RequiredCompanyId;
            var company = await db.Companies.SingleOrDefaultAsync(c => c.Id == companyId, ct)
                ?? throw new DomainException(Errors.NotFound("company"));
            Apply(company, request, country);
            await db.SaveChangesAsync(ct);
            return ToDto(company);
        }).Validate<CompanyRequest>().RequirePermission(PlatformPermissions.ManageCompany);
    }

    public static IQueryable<CompanyDto> CompaniesOf(IdentityDb db, Guid userId) =>
        from m in db.CompanyMemberships
        join c in db.Companies on m.CompanyId equals c.Id
        where m.UserId == userId
        orderby c.Name
        select new CompanyDto(c.Id, c.Name, c.Ico, c.Dic, c.IcDph, c.Street, c.City, c.PostalCode, c.Country, c.BaseCurrency);

    private static void Apply(Company company, CompanyRequest request, ICountryProfile country)
    {
        company.Name = request.Name.Trim();
        company.Ico = Blank(request.Ico);
        company.Dic = Blank(request.Dic);
        company.IcDph = Blank(request.IcDph)?.ToUpperInvariant();
        company.Street = Blank(request.Street);
        company.City = Blank(request.City);
        company.PostalCode = Blank(request.PostalCode);
        company.Country = country.Code;
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static CompanyDto ToDto(Company c) =>
        new(c.Id, c.Name, c.Ico, c.Dic, c.IcDph, c.Street, c.City, c.PostalCode, c.Country, c.BaseCurrency);
}
