using Eelarveanaluutik.Contracts;

namespace Eelarveanaluutik.Api.Repositories;

public record MonthlyExpenseTotal(int Year, int Month, decimal Expenses);

public interface IAnalyticsRepository
{
    Task<IReadOnlyList<CategorySpendingDto>> GetCategoriesAsync(Guid userId, DateOnly month, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MonthlyExpenseTotal>> GetMonthsAsync(Guid userId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default);
    Task<DateOnly?> GetFirstTransactionDateAsync(Guid userId, DateOnly before, CancellationToken cancellationToken = default);
}
