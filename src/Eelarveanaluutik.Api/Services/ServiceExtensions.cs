using Eelarveanaluutik.Api.Repositories;

namespace Eelarveanaluutik.Api.Services;

public static class ServiceExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<ITransactionRepository, TransactionRepository>();
        services.AddScoped<IBudgetRepository, BudgetRepository>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<ITransactionService, TransactionService>();
        services.AddScoped<IBudgetService, BudgetService>();
        services.AddScoped<ICategoryRuleRepository, CategoryRuleRepository>();
        services.AddScoped<ICategoryRuleService, CategoryRuleService>();
        services.AddScoped<IImportRepository, ImportRepository>();
        services.AddScoped<ICsvImportParser, CsvImportParser>();
        services.AddScoped<IImportService, ImportService>();
        services.AddScoped<IImportProcessor, ImportProcessor>();
        services.AddScoped<IReportRepository, ReportRepository>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IAnalyticsRepository, AnalyticsRepository>();
        services.AddScoped<IAnalyticsService, AnalyticsService>();
        return services;
    }
}
