using System.Security.Claims;
using ErpMini.Infrastructure.Auth;
using ErpMini.SharedKernel;
using Microsoft.AspNetCore.Http;

namespace ErpMini.Infrastructure.Tenancy;

/// <summary>Request-scoped holder of the active company, filled by <see cref="TenantMiddleware"/>.</summary>
public sealed class TenantContext : ITenantContext
{
    public Guid? CompanyId { get; private set; }

    public void Set(Guid companyId) => CompanyId = companyId;
}

public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid? UserId =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirstValue(ErpClaims.Subject), out var id) ? id : null;
}

/// <summary>
/// Reads the <c>X-Company-Id</c> header and accepts it only if the token lists the user as a
/// member of that company. Membership travels in the JWT, so every host (all-in-one or a
/// standalone module) can check it without calling the identity database.
/// </summary>
public sealed class TenantMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Company-Id";

    public async Task InvokeAsync(HttpContext context, TenantContext tenant)
    {
        if (context.Request.Headers.TryGetValue(HeaderName, out var header) && !string.IsNullOrWhiteSpace(header))
        {
            if (!Guid.TryParse(header, out var companyId))
            {
                throw new DomainException(Errors.Tenant.NotSelected.WithMessage($"Invalid {HeaderName} header."));
            }

            if (context.User.Identity?.IsAuthenticated == true)
            {
                var isMember = context.User.FindAll(ErpClaims.Company)
                    .Any(c => Guid.TryParse(c.Value, out var id) && id == companyId);
                Guard.Against(!isMember, Errors.Tenant.NotMember);
                tenant.Set(companyId);
            }
        }

        await next(context);
    }
}
