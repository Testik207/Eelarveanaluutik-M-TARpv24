using System.Globalization;
using Eelarveanaluutik.Api.Models;

namespace Eelarveanaluutik.Api.Services;

public record ParsedTransaction(DateOnly Date, decimal Amount, TransactionType Type, string Description, string Category);

public static class ImportRowValidator
{
    public static ParsedTransaction Parse(ImportRowData data)
    {
        if (!DateOnly.TryParseExact(data.Date.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            throw new ArgumentException("Use a valid date in yyyy-MM-dd format.");
        if (!decimal.TryParse(data.Amount.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) ||
            amount <= 0 || amount > 9999999999999999.99m || decimal.Round(amount, 2) != amount)
            throw new ArgumentException("Amount must be positive, use a decimal point and at most two decimal places.");
        var typeText = data.Type.Trim();
        if (!string.Equals(typeText, "Income", StringComparison.OrdinalIgnoreCase) && !string.Equals(typeText, "Expense", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Type must be Income or Expense.");
        var description = data.Description.Trim();
        if (description.Length is 0 or > 500) throw new ArgumentException("Description must contain 1-500 characters.");
        var category = data.Category.Trim();
        if (category.Length > 80) throw new ArgumentException("Category must contain at most 80 characters.");
        return new ParsedTransaction(date, amount, Enum.Parse<TransactionType>(typeText, true), description, category);
    }
}
