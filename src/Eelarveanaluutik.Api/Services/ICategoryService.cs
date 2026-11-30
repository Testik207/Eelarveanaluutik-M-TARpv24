using Eelarveanaluutik.Contracts;

namespace Eelarveanaluutik.Api.Services;

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryDto>> ListAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<CategoryDto> CreateAsync(Guid userId, string name, CancellationToken cancellationToken = default);
    Task<CategoryDto> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
    Task<CategoryDto> UpdateAsync(Guid userId, Guid id, string name, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
}
