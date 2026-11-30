using System.ComponentModel.DataAnnotations;

namespace Eelarveanaluutik.Contracts;

public class TransactionRequest : IValidatableObject
{
    public Guid CategoryId { get; set; }

    [Range(typeof(decimal), "0.01", "9999999999999999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal Amount { get; set; }

    [Required, RegularExpression("^(Income|Expense)$")]
    public string Type { get; set; } = string.Empty;

    public DateOnly Date { get; set; }

    [Required, StringLength(500)]
    public string Description { get; set; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (CategoryId == Guid.Empty) yield return new ValidationResult("A category is required.", [nameof(CategoryId)]);
        if (Date == default) yield return new ValidationResult("A transaction date is required.", [nameof(Date)]);
        if (decimal.Round(Amount, 2) != Amount) yield return new ValidationResult("Use at most two decimal places.", [nameof(Amount)]);
    }
}
