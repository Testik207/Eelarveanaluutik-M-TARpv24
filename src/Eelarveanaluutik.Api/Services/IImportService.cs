using Eelarveanaluutik.Contracts;

namespace Eelarveanaluutik.Api.Services;

public interface IImportService
{
    Task<ImportDto> UploadAsync(Guid userId, string fileName, long length, Stream stream, CancellationToken cancellationToken = default);
    Task<ImportDto> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
}
