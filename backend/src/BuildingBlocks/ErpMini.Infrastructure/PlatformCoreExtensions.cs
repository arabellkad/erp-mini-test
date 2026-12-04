using System.Text;
using ErpMini.Infrastructure.Auth;
using ErpMini.Infrastructure.Tenancy;
using ErpMini.Infrastructure.Web;
using ErpMini.SharedKernel;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace ErpMini.Infrastructure;

public static class PlatformCoreExtensions
{
    /// <summary>
    /// Services every host needs, whichever modules it runs: JWT validation, tenancy,
    /// permission-based authorization, ProblemDetails error handling and OpenAPI.
    /// </summary>
    public static IServiceCollection AddErpPlatformCore(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();

        services.AddHttpContextAccessor();
        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
        services.AddScoped<ICurrentUser, HttpCurrentUser>();

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                    NameClaimType = ErpClaims.Name,
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
            });
        services.AddAuthorization();
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();

        // Numbers are numbers on the wire (also in the OpenAPI schema), not "number | string".
        services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.Strict);
        services.AddProblemDetails();
        services.AddExceptionHandler<ErpExceptionHandler>();
        services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = "ERP Mini API";
            return Task.CompletedTask;
        }));

        return services;
    }

    /// <summary>Languages the platform serves. Add a culture here and a message file in the frontend.</summary>
    public static readonly string[] SupportedCultures = ["sk", "en", "cs", "pl", "hu"];

    /// <summary>Middleware order: errors → language → authentication → tenant → authorization.</summary>
    public static WebApplication UseErpPlatformCore(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseRequestLocalization(options => options
            .SetDefaultCulture(SupportedCultures[0])
            .AddSupportedCultures(SupportedCultures)
            .AddSupportedUICultures(SupportedCultures));
        app.UseStatusCodePages();
        app.UseAuthentication();
        app.UseMiddleware<TenantMiddleware>();
        app.UseAuthorization();
        return app;
    }
}
