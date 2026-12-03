using Eelarveanaluutik.Api.Models;

namespace Eelarveanaluutik.Api.Repositories;

public interface IImportRepository
{
    Task AddAsync(CsvImport import, CancellationToken cancellationToken = default);
    Task<CsvImport?> GetForUserAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
}
