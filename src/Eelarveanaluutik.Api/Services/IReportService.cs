using Eelarveanaluutik.Contracts;

namespace Eelarveanaluutik.Api.Services;

public interface IReportService
{
    Task<MonthlyReportRunDto> CreateAsync(string month, Guid? userId, CancellationToken cancellationToken = default);
    Task<MonthlyReportDto> GetAsync(Guid userId, string month, CancellationToken cancellationToken = default);
}
