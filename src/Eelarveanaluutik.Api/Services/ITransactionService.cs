using Eelarveanaluutik.Contracts;

namespace Eelarveanaluutik.Api.Services;

public interface ITransactionService
{
    Task<PageResult<TransactionDto>> ListAsync(Guid userId, TransactionQuery query, CancellationToken cancellationToken = default);
    Task<TransactionDto> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
    Task<TransactionDto> CreateAsync(Guid userId, TransactionRequest request, CancellationToken cancellationToken = default);
    Task<TransactionDto> UpdateAsync(Guid userId, Guid id, TransactionRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
}
