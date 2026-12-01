using Eelarveanaluutik.Api.Models;

namespace Eelarveanaluutik.Api.Repositories;

public interface IBudgetRepository
{
    Task<MonthlyBudget?> GetForMonthAsync(Guid userId, DateOnly month, CancellationToken cancellationToken = default);
    Task<MonthlyBudget> SetAsync(Guid userId, DateOnly month, decimal amount, CancellationToken cancellationToken = default);
}
