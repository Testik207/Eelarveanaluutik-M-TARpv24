using Eelarveanaluutik.Api.Models;

namespace Eelarveanaluutik.Api.Repositories;

public interface ITransactionRepository
{
    Task<IReadOnlyList<Transaction>> ListForUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<Transaction?> GetForUserAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(Transaction transaction, CancellationToken cancellationToken = default);
    Task UpdateAsync(Transaction transaction, CancellationToken cancellationToken = default);
    Task DeleteAsync(Transaction transaction, CancellationToken cancellationToken = default);
}
