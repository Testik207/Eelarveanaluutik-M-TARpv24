using System.ComponentModel.DataAnnotations;

namespace Eelarveanaluutik.Contracts;

public class TransactionQuery : IValidatableObject
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public Guid? Category { get; set; }

    [StringLength(200)]
    public string? Search { get; set; }

    [Required, RegularExpression("^(date|amount|description)$")]
    public string SortBy { get; set; } = "date";

    [Required, RegularExpression("^(asc|desc)$")]
    public string SortDirection { get; set; } = "desc";

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (From > To) yield return new ValidationResult("From must not be later than To.", [nameof(From)]);
        if (Category == Guid.Empty) yield return new ValidationResult("Use a valid category ID.", [nameof(Category)]);
        if ((long)(Page - 1) * PageSize > int.MaxValue)
            yield return new ValidationResult("The requested page is too large.", [nameof(Page)]);
    }
}
