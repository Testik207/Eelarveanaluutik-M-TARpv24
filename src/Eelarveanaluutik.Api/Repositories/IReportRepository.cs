using Eelarveanaluutik.Api.Models;

namespace Eelarveanaluutik.Api.Repositories;

public interface IReportRepository
{
    Task<int> CreateMonthlyAsync(DateOnly month, Guid? userId, DateTime createdAtUtc, CancellationToken cancellationToken = default);
    Task<MonthlyReport?> GetForUserAsync(Guid userId, DateOnly month, CancellationToken cancellationToken = default);
}
