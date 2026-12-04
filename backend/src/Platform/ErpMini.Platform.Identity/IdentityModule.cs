using ErpMini.Infrastructure.Persistence;
using ErpMini.Platform.Identity.Domain;
using ErpMini.Platform.Identity.Endpoints;
using ErpMini.Platform.Identity.Persistence;
using ErpMini.Platform.Identity.Services;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ErpMini.Platform.Identity;

public sealed class IdentityModuleOptions
{
    public const string SectionName = "Identity";

    public bool AllowSelfRegistration { get; set; } = true;
}

public static class IdentityModule
{
    /// <summary>Users, companies, memberships and token issuing. Only the host that issues tokens needs this.</summary>
    public static IServiceCollection AddPlatformIdentity(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<IdentityModuleOptions>(configuration.GetSection(IdentityModuleOptions.SectionName));
        services.AddModuleDbContext<IdentityDb>(configuration, IdentityDb.Schema);
        services
            .AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<IdentityDb>();
        services.AddScoped<TokenService>();
        services.AddValidatorsFromAssemblyContaining<RegisterRequestValidator>(includeInternalTypes: true);
        return services;
    }

    public static IEndpointRouteBuilder MapPlatformIdentity(this IEndpointRouteBuilder routes)
    {
        AuthEndpoints.Map(routes);
        CompanyEndpoints.Map(routes);
        return routes;
    }
}

public static class IdentityMigrations
{
    public static async Task MigratePlatformIdentityAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        await Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.MigrateAsync(
            scope.ServiceProvider.GetRequiredService<IdentityDb>().Database, ct);
    }
}
