using ErpMini.Accounting.Application.Abstractions;
using ErpMini.Accounting.Infrastructure.Countries;
using ErpMini.Accounting.Infrastructure.Persistence;
using ErpMini.Infrastructure.Persistence;
using ErpMini.SharedKernel.Countries;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ErpMini.Accounting.Infrastructure;

public static class AccountingInfrastructure
{
    public static IServiceCollection AddAccountingInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<AccountingDbContext>(configuration, AccountingDbContext.SchemaName);
        services.AddScoped<IAccountingDb>(sp => sp.GetRequiredService<AccountingDbContext>());
        services.AddSingleton(sp => AccountingCountryPacks.For(sp.GetRequiredService<ICountryProfile>().Code));
        return services;
    }
}
