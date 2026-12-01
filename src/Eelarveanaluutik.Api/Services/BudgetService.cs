using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Eelarveanaluutik.Api.Repositories;
using Eelarveanaluutik.Contracts;

namespace Eelarveanaluutik.Api.Services;

public class BudgetService(IBudgetRepository budgets, ITransactionRepository transactions) : IBudgetService
{
    public async Task<MonthlyBudgetDto> SetAsync(Guid userId, string month, BudgetRequest request, CancellationToken cancellationToken = default)
    {
        var date = ParseMonth(month);
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(request, new ValidationContext(request), errors, validateAllProperties: true))
            throw new RequestValidationException(errors.SelectMany(error => error.MemberNames.Select(member =>
                    (member, message: error.ErrorMessage ?? "Invalid value.")))
                .GroupBy(x => x.member).ToDictionary(x => x.Key, x => x.Select(y => y.message).ToArray()));
        var budget = await budgets.SetAsync(userId, date, request.Amount!.Value, cancellationToken);
        return new MonthlyBudgetDto(month, budget.Amount);
    }

    public async Task<MonthlySummaryDto> GetSummaryAsync(Guid userId, string month, CancellationToken cancellationToken = default)
    {
        var date = ParseMonth(month);
        var budget = await budgets.GetForMonthAsync(userId, date, cancellationToken);
        var totals = await transactions.GetTotalsForMonthAsync(userId, date, cancellationToken);
        var remaining = budget?.Amount - totals.Expenses;
        return new MonthlySummaryDto(month, totals.Income, totals.Expenses, totals.Income - totals.Expenses,
            budget?.Amount, remaining, remaining < 0);
    }

    private static DateOnly ParseMonth(string month)
    {
        if (month.Length != 7 || !DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            throw new RequestValidationException(new Dictionary<string, string[]> { ["Month"] = ["Use a valid month in yyyy-MM format."] });
        return date;
    }
}
