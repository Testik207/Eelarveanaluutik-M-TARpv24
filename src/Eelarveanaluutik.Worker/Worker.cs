using System.Text.Json;

namespace Eelarveanaluutik.Worker;

public class Worker(IImportQueueProcessor processor, IMonthlyReportScheduler reports, TimeProvider time, ILogger<Worker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10), time);
        logger.LogInformation("Import Worker started.");
        try
        {
            do
            {
                try { await processor.RunOnceAsync(stoppingToken); }
                catch (Exception error) when (error is HttpRequestException or JsonException or InvalidOperationException ||
                                               error is OperationCanceledException && !stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning(error, "The import API is unavailable; retrying on the next poll.");
                }
                try { await reports.RunOnceAsync(stoppingToken); }
                catch (Exception error) when (error is HttpRequestException or JsonException or InvalidOperationException ||
                                               error is OperationCanceledException && !stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning(error, "Monthly reports could not be created; retrying on the next poll.");
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        logger.LogInformation("Import Worker stopped.");
    }
}
