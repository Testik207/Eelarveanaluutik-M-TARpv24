using System.Globalization;
using Eelarveanaluutik.Contracts;

namespace Eelarveanaluutik.Worker;

public interface IMonthlyReportApiClient
{
    Task<MonthlyReportRunDto> CreateMonthlyReportsAsync(string month, CancellationToken cancellationToken);
}

public interface IMonthlyReportScheduler
{
    Task RunOnceAsync(CancellationToken cancellationToken);
}

public class MonthlyReportScheduler(IMonthlyReportApiClient api, TimeProvider time) : IMonthlyReportScheduler
{
    private string? completedMonth;
    public async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        if (now.Day != 1) return;
        var month = new DateOnly(now.Year, now.Month, 1).AddMonths(-1).ToString("yyyy-MM", CultureInfo.InvariantCulture);
        if (completedMonth == month) return;
        await api.CreateMonthlyReportsAsync(month, cancellationToken);
        completedMonth = month;
    }
}
