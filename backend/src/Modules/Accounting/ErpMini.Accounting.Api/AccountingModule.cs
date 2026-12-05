using ErpMini.Accounting.Application;
using ErpMini.Accounting.Application.Abstractions;
using ErpMini.Accounting.Infrastructure;
using ErpMini.Accounting.Infrastructure.Persistence;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ErpMini.Accounting.Api;

/// <summary>Entry point of the accounting module (Modul podvojného účtovníctva) for any host.</summary>
public static class AccountingModule
{
    public static IServiceCollection AddAccountingModule(this IServiceCollection services, IConfiguration configuration) =>
        services
            .AddAccountingApplication()
            .AddAccountingInfrastructure(configuration);

    public static IEndpointRouteBuilder MapAccountingEndpoints(this IEndpointRouteBuilder routes)
    {
        // Fails at startup when the instance's country has no accounting pack (ADR 0005).
        routes.ServiceProvider.GetRequiredService<IAccountingCountryPack>();
        AccountingEndpoints.Map(routes);
        return routes;
    }

    /// <summary>Applies pending migrations of the accounting schema.</summary>
    public static async Task MigrateAccountingAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AccountingDbContext>().Database.MigrateAsync(ct);
    }
}
