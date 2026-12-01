using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Contracts;

namespace Eelarveanaluutik.Api.Repositories;

public interface ITransactionRepository
{
    Task<TransactionTotals> GetTotalsForMonthAsync(Guid userId, DateOnly month, CancellationToken cancellationToken = default);
    Task<PageResult<Transaction>> ListForUserAsync(Guid userId, TransactionQuery query, CancellationToken cancellationToken = default);
    Task<Transaction?> GetForUserAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(Transaction transaction, CancellationToken cancellationToken = default);
    Task UpdateAsync(Transaction transaction, CancellationToken cancellationToken = default);
    Task DeleteAsync(Transaction transaction, CancellationToken cancellationToken = default);
}

public record TransactionTotals(decimal Income, decimal Expenses);
