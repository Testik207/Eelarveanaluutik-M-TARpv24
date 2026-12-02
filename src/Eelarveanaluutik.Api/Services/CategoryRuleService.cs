using System.ComponentModel.DataAnnotations;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Repositories;
using Eelarveanaluutik.Contracts;

namespace Eelarveanaluutik.Api.Services;

public class CategoryRuleService(ICategoryRuleRepository rules, ICategoryRepository categories) : ICategoryRuleService
{
    public async Task<IReadOnlyList<CategoryRuleDto>> ListAsync(Guid userId, CancellationToken cancellationToken = default) =>
        (await rules.ListForUserAsync(userId, cancellationToken)).Select(ToDto).ToList();

    public async Task<CategoryRuleDto> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
        ToDto(await FindAsync(userId, id, cancellationToken));

    public async Task<CategoryRuleDto> CreateAsync(Guid userId, CategoryRuleRequest request, CancellationToken cancellationToken = default)
    {
        Validate(request);
        var category = await GetCategoryAsync(userId, request.CategoryId, cancellationToken);
        var rule = new CategoryRule { UserId = userId };
        Apply(rule, request, category);
        await rules.AddAsync(rule, cancellationToken);
        return ToDto(rule);
    }

    public async Task<CategoryRuleDto> UpdateAsync(Guid userId, Guid id, CategoryRuleRequest request, CancellationToken cancellationToken = default)
    {
        var rule = await FindAsync(userId, id, cancellationToken);
        Validate(request);
        Apply(rule, request, await GetCategoryAsync(userId, request.CategoryId, cancellationToken));
        await rules.UpdateAsync(rule, cancellationToken);
        return ToDto(rule);
    }

    public async Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
        await rules.DeleteAsync(await FindAsync(userId, id, cancellationToken), cancellationToken);

    public async Task<RuleMatchDto?> MatchAsync(Guid userId, RuleMatchRequest request, CancellationToken cancellationToken = default)
    {
        Validate(request);
        var rule = CategoryRuleMatcher.Match(await rules.ListForUserAsync(userId, cancellationToken), request.Description);
        return rule is null ? null : new RuleMatchDto(rule.Id, rule.CategoryId, rule.Category.Name);
    }

    private async Task<CategoryRule> FindAsync(Guid userId, Guid id, CancellationToken cancellationToken) =>
        await rules.GetForUserAsync(userId, id, cancellationToken) ?? throw new RecordNotFoundException();

    private async Task<Category> GetCategoryAsync(Guid userId, Guid id, CancellationToken cancellationToken) =>
        await categories.GetForUserAsync(userId, id, cancellationToken) ?? throw new RequestValidationException(
            new Dictionary<string, string[]> { ["CategoryId"] = ["Choose one of your categories."] });

    private static void Apply(CategoryRule rule, CategoryRuleRequest request, Category category)
    {
        rule.Keyword = request.Keyword.Trim();
        rule.Priority = request.Priority;
        rule.Category = category;
        rule.CategoryId = category.Id;
    }
    private static CategoryRuleDto ToDto(CategoryRule rule) => new(rule.Id, rule.Keyword, rule.CategoryId, rule.Category.Name, rule.Priority);
    private static void Validate(object request)
    {
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(request, new ValidationContext(request), errors, validateAllProperties: true))
            throw new RequestValidationException(errors.SelectMany(x => x.MemberNames.Select(member => (member, message: x.ErrorMessage ?? "Invalid value.")))
                .GroupBy(x => x.member).ToDictionary(x => x.Key, x => x.Select(y => y.message).ToArray()));
    }
}
