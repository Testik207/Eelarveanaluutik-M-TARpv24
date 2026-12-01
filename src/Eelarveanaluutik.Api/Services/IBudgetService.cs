using Eelarveanaluutik.Contracts;

namespace Eelarveanaluutik.Api.Services;

public interface IBudgetService
{
    Task<MonthlyBudgetDto> SetAsync(Guid userId, string month, BudgetRequest request, CancellationToken cancellationToken = default);
    Task<MonthlySummaryDto> GetSummaryAsync(Guid userId, string month, CancellationToken cancellationToken = default);
}
