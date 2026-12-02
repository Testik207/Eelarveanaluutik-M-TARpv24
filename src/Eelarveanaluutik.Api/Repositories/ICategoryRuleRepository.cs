using Eelarveanaluutik.Api.Models;

namespace Eelarveanaluutik.Api.Repositories;

public interface ICategoryRuleRepository
{
    Task<IReadOnlyList<CategoryRule>> ListForUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<CategoryRule?> GetForUserAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(CategoryRule rule, CancellationToken cancellationToken = default);
    Task UpdateAsync(CategoryRule rule, CancellationToken cancellationToken = default);
    Task DeleteAsync(CategoryRule rule, CancellationToken cancellationToken = default);
}
