namespace Eelarveanaluutik.Worker;

public static class WorkerExtensions
{
    public static IServiceCollection AddImportWorker(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ImportApiOptions>().Bind(configuration.GetSection("ImportApi"))
            .Validate(x => Uri.TryCreate(x.BaseUrl, UriKind.Absolute, out var uri) && (uri.Scheme == "http" || uri.Scheme == "https"), "ImportApi:BaseUrl must be an HTTP URL.")
            .Validate(x => !string.IsNullOrWhiteSpace(x.Email) && !string.IsNullOrWhiteSpace(x.Password),
                "Set ImportApi:Email and ImportApi:Password using Worker user secrets or environment variables.")
            .ValidateOnStart();
        services.AddSingleton(TimeProvider.System);
        services.AddHttpClient(ImportApiClient.ClientName, (provider, client) =>
        {
            var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<ImportApiOptions>>().Value;
            client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(30);
        });
        services.AddSingleton<ImportApiClient>();
        services.AddSingleton<IImportApiClient>(provider => provider.GetRequiredService<ImportApiClient>());
        services.AddSingleton<IMonthlyReportApiClient>(provider => provider.GetRequiredService<ImportApiClient>());
        services.AddSingleton<IMonthlyReportScheduler, MonthlyReportScheduler>();
        services.AddSingleton<IImportQueueProcessor, ImportQueueProcessor>();
        services.AddHostedService<Worker>();
        return services;
    }
}
