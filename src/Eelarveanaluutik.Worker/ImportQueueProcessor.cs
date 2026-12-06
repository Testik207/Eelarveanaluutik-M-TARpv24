using System.Text.Json;

namespace Eelarveanaluutik.Worker;

public interface IImportQueueProcessor
{
    Task RunOnceAsync(CancellationToken cancellationToken);
}

public class ImportQueueProcessor(IImportApiClient api, ILogger<ImportQueueProcessor> logger) : IImportQueueProcessor
{
    public async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        var pending = await api.GetPendingAsync(cancellationToken);
        foreach (var import in pending)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var previous = -1;
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var progress = await api.ProcessBatchAsync(import.Id, cancellationToken);
                    if (progress.Status is "Completed" or "Failed") break;
                    if (progress.ProcessedRows <= previous)
                    {
                        logger.LogWarning("Import {ImportId} made no progress; waiting for the next poll.", import.Id);
                        break;
                    }
                    previous = progress.ProcessedRows;
                }
            }
            catch (Exception error) when (error is HttpRequestException or JsonException or InvalidOperationException ||
                                           error is OperationCanceledException && !cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(error, "Import {ImportId} could not be processed; it will be checked again.", import.Id);
            }
        }
    }
}
