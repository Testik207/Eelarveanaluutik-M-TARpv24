using Eelarveanaluutik.Api.Repositories;
using Eelarveanaluutik.Contracts;

namespace Eelarveanaluutik.Api.Services;

public class ReportService(IReportRepository reports, TimeProvider time) : IReportService
{
    public async Task<MonthlyReportRunDto> CreateAsync(string month, Guid? userId, CancellationToken cancellationToken = default)
    {
        var date = CalendarMonth.Parse(month);
        var now = time.GetUtcNow();
        var current = new DateOnly(now.Year, now.Month, 1);
        if (date >= current) throw new RequestValidationException(new Dictionary<string, string[]> { ["Month"] = ["Reports can only be created for completed months."] });
        var created = await reports.CreateMonthlyAsync(date, userId, now.UtcDateTime, cancellationToken);
        return new MonthlyReportRunDto(CalendarMonth.Format(date), created);
    }

    public async Task<MonthlyReportDto> GetAsync(Guid userId, string month, CancellationToken cancellationToken = default)
    {
        var date = CalendarMonth.Parse(month);
        var report = await reports.GetForUserAsync(userId, date, cancellationToken) ?? throw new RecordNotFoundException();
        return new MonthlyReportDto(report.Id, CalendarMonth.Format(report.Month), report.TotalIncome, report.TotalExpenses, report.CreatedAtUtc);
    }
}
