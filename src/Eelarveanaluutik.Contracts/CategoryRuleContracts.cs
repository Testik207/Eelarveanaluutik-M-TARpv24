using System.ComponentModel.DataAnnotations;

namespace Eelarveanaluutik.Contracts;

public class CategoryRuleRequest : IValidatableObject
{
    [Required, StringLength(120)]
    public string Keyword { get; set; } = string.Empty;
    public Guid CategoryId { get; set; }
    [Range(0, 1000)]
    public int Priority { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (CategoryId == Guid.Empty) yield return new ValidationResult("A category is required.", [nameof(CategoryId)]);
    }
}

public class RuleMatchRequest
{
    [Required, StringLength(500)]
    public string Description { get; set; } = string.Empty;
}

public record CategoryRuleDto(Guid Id, string Keyword, Guid CategoryId, string CategoryName, int Priority);
public record RuleMatchDto(Guid RuleId, Guid CategoryId, string CategoryName);
