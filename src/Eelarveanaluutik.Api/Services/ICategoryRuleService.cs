using Eelarveanaluutik.Contracts;

namespace Eelarveanaluutik.Api.Services;

public interface ICategoryRuleService
{
    Task<IReadOnlyList<CategoryRuleDto>> ListAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<CategoryRuleDto> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
    Task<CategoryRuleDto> CreateAsync(Guid userId, CategoryRuleRequest request, CancellationToken cancellationToken = default);
    Task<CategoryRuleDto> UpdateAsync(Guid userId, Guid id, CategoryRuleRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);
    Task<RuleMatchDto?> MatchAsync(Guid userId, RuleMatchRequest request, CancellationToken cancellationToken = default);
}
