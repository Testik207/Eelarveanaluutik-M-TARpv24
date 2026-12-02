using Eelarveanaluutik.Api.Models;

namespace Eelarveanaluutik.Api.Services;

public static class CategoryRuleMatcher
{
    public static CategoryRule? Match(IEnumerable<CategoryRule> rules, string description) => rules
        .Where(x => !string.IsNullOrWhiteSpace(x.Keyword) && description.Contains(x.Keyword.Trim(), StringComparison.OrdinalIgnoreCase))
        .OrderByDescending(x => x.Priority).ThenByDescending(x => x.Keyword.Trim().Length).ThenBy(x => x.Id)
        .FirstOrDefault();
}
