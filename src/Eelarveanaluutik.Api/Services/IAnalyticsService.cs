using Eelarveanaluutik.Contracts;

namespace Eelarveanaluutik.Api.Services;

public interface IAnalyticsService
{
    Task<SpendingAnalyticsDto> GetSpendingAsync(Guid userId, string month, CancellationToken cancellationToken = default);
    Task<ExpenseForecastDto> GetForecastAsync(Guid userId, CancellationToken cancellationToken = default);
}
