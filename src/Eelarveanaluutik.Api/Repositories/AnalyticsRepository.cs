using Eelarveanaluutik.Api.Data;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Eelarveanaluutik.Api.Repositories;

public class AnalyticsRepository(BudgetDbContext context) : IAnalyticsRepository
{
    public Task<DateOnly?> GetFirstTransactionDateAsync(Guid userId, DateOnly before, CancellationToken cancellationToken = default) =>
        context.Transactions.AsNoTracking().Where(x => x.UserId == userId && x.Date < before)
            .Select(x => (DateOnly?)x.Date).MinAsync(cancellationToken);

    public async Task<IReadOnlyList<CategorySpendingDto>> GetCategoriesAsync(Guid userId, DateOnly month, CancellationToken cancellationToken = default)
    {
        var lastDay = CalendarMonth.LastDay(month);
        return await context.Transactions.AsNoTracking().Where(x => x.UserId == userId && x.Type == TransactionType.Expense && x.Date >= month && x.Date <= lastDay)
            .GroupBy(x => new { x.CategoryId, x.Category.Name })
            .OrderByDescending(group => group.Sum(x => x.Amount)).ThenBy(group => group.Key.CategoryId)
            .Select(group => new CategorySpendingDto(group.Key.CategoryId, group.Key.Name, group.Sum(x => x.Amount)))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MonthlyExpenseTotal>> GetMonthsAsync(Guid userId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default) =>
        await context.Transactions.AsNoTracking().Where(x => x.UserId == userId && x.Type == TransactionType.Expense && x.Date >= from && x.Date <= to)
            .GroupBy(x => new { x.Date.Year, x.Date.Month })
            .OrderBy(group => group.Key.Year).ThenBy(group => group.Key.Month)
            .Select(group => new MonthlyExpenseTotal(group.Key.Year, group.Key.Month, group.Sum(x => x.Amount)))
            .ToListAsync(cancellationToken);
}
