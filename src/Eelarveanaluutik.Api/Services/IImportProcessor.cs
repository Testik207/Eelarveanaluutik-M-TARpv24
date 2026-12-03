using Eelarveanaluutik.Contracts;

namespace Eelarveanaluutik.Api.Services;

public interface IImportProcessor
{
    Task<IReadOnlyList<PendingImportDto>> ListPendingAsync(CancellationToken cancellationToken = default);
    Task<ImportDto> ProcessBatchAsync(Guid id, int size, CancellationToken cancellationToken = default);
}
