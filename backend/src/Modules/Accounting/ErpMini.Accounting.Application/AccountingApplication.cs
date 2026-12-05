using ErpMini.Accounting.Application.Services;
using ErpMini.Accounting.Application.Validation;
using ErpMini.Accounting.Contracts;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace ErpMini.Accounting.Application;

public static class AccountingApplication
{
    public static IServiceCollection AddAccountingApplication(this IServiceCollection services)
    {
        services.AddScoped<FiscalYearService>();
        services.AddScoped<AccountService>();
        services.AddScoped<NumberSeriesService>();
        services.AddScoped<JournalService>();
        services.AddScoped<IJournalPostingApi>(sp => sp.GetRequiredService<JournalService>());
        services.AddScoped<PostingTemplateService>();
        services.AddScoped<IPostingTemplateApi>(sp => sp.GetRequiredService<PostingTemplateService>());
        services.AddScoped<ReportService>();
        services.AddScoped<YearClosingService>();
        services.AddValidatorsFromAssemblyContaining<JournalEntryRequestValidator>();
        return services;
    }
}
