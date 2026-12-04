using ErpMini.Infrastructure.Auth;
using ErpMini.Infrastructure.Web;
using ErpMini.Platform.Contracts;
using ErpMini.Platform.Identity.Domain;
using ErpMini.Platform.Identity.Persistence;
using ErpMini.SharedKernel;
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

public sealed class CompanyRequestValidator : AbstractValidator<CompanyRequest>
{
    public CompanyRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        // IČO: 8 digits; DIČ: 10 digits; IČ DPH: country prefix + 10 digits (SK1234567890).
        RuleFor(x => x.Ico).Matches(@"^\d{8}$").WithErrorCode("company.ico.invalid").When(x => !string.IsNullOrEmpty(x.Ico));
        RuleFor(x => x.Dic).Matches(@"^\d{10}$").WithErrorCode("company.dic.invalid").When(x => !string.IsNullOrEmpty(x.Dic));
        RuleFor(x => x.IcDph).Matches(@"^[A-Z]{2}\d{8,12}$").WithErrorCode("company.icdph.invalid").When(x => !string.IsNullOrEmpty(x.IcDph));
        RuleFor(x => x.Street).MaximumLength(200);
        RuleFor(x => x.City).MaximumLength(100);
        RuleFor(x => x.PostalCode).MaximumLength(10);
        RuleFor(x => x.Country).Length(2).When(x => x.Country is not null);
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
        group.MapPost("/", async (CompanyRequest request, ICurrentUser user, IdentityDb db, IClock clock, CancellationToken ct) =>
        {
            var company = new Company { Name = request.Name, CreatedAt = clock.UtcNow };
            Apply(company, request);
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
        group.MapPut("/current", async (CompanyRequest request, ITenantContext tenant, IdentityDb db, CancellationToken ct) =>
        {
            var companyId = tenant.RequiredCompanyId;
            var company = await db.Companies.SingleOrDefaultAsync(c => c.Id == companyId, ct)
                ?? throw new DomainException(Errors.NotFound("company"));
            Apply(company, request);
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

    private static void Apply(Company company, CompanyRequest request)
    {
        company.Name = request.Name.Trim();
        company.Ico = Blank(request.Ico);
        company.Dic = Blank(request.Dic);
        company.IcDph = Blank(request.IcDph);
        company.Street = Blank(request.Street);
        company.City = Blank(request.City);
        company.PostalCode = Blank(request.PostalCode);
        company.Country = request.Country ?? "SK";
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static CompanyDto ToDto(Company c) =>
        new(c.Id, c.Name, c.Ico, c.Dic, c.IcDph, c.Street, c.City, c.PostalCode, c.Country, c.BaseCurrency);
}
