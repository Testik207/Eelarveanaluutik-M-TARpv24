using System.ComponentModel.DataAnnotations;

namespace Eelarveanaluutik.Contracts;

public class BudgetRequest : IValidatableObject
{
    [Required, Range(typeof(decimal), "0", "9999999999999999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? Amount { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Amount is { } amount && decimal.Round(amount, 2) != amount)
            yield return new ValidationResult("Use at most two decimal places.", [nameof(Amount)]);
    }
}

public record MonthlyBudgetDto(string Month, decimal Amount);

public record MonthlySummaryDto(string Month, decimal Income, decimal Expenses, decimal Balance,
    decimal? BudgetAmount, decimal? RemainingBudget, bool IsOverBudget);
