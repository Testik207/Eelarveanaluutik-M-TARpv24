using Eelarveanaluutik.Api.Models;

namespace Eelarveanaluutik.Api.Repositories;

public interface IImportRepository
{
    Task AddAsync(CsvImport import, CancellationToken cancellationToken = default);
    Task<CsvImport?> GetForUserAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Guid>> ListPendingAsync(CancellationToken cancellationToken = default);
    Task<IImportBatch?> BeginBatchAsync(Guid id, int size, CancellationToken cancellationToken = default);
}

public interface IImportBatch : IAsyncDisposable
{
    CsvImport Import { get; }
    IReadOnlyList<CsvImportRow> Rows { get; }
    IReadOnlyList<Category> Categories { get; }
    IReadOnlyList<CategoryRule> Rules { get; }
    void AddTransaction(Transaction transaction);
    Task CommitAsync(CancellationToken cancellationToken = default);
}
