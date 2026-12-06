using Eelarveanaluutik.Contracts;
using Microsoft.AspNetCore.SignalR;

namespace Eelarveanaluutik.Api.Live;

public interface IImportNotifier
{
    Task PublishAsync(Guid userId, ImportDto import);
}

public class ImportNotifier(IHubContext<ImportHub> hub, ILogger<ImportNotifier> logger) : IImportNotifier
{
    public async Task PublishAsync(Guid userId, ImportDto import)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var message = new ImportProgressDto(import.Id, import.ProcessedRows, import.TotalRows, import.FailedRows, import.Status);
            var client = hub.Clients.Group(ImportHub.UserGroup(userId));
            await client.SendAsync("ImportProgress", message, timeout.Token);
            if (import.Status is "Completed" or "Failed") await client.SendAsync("ImportCompleted", message, timeout.Token);
        }
        catch (Exception error)
        {
            // A transport failure must not undo or obscure an already committed batch.
            logger.LogWarning(error, "Could not publish progress for import {ImportId}.", import.Id);
        }
    }
}
