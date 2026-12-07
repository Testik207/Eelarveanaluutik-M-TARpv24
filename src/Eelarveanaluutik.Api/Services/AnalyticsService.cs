using Eelarveanaluutik.Api.Repositories;
using Eelarveanaluutik.Contracts;

namespace Eelarveanaluutik.Api.Services;

public class AnalyticsService(IAnalyticsRepository analytics) : IAnalyticsService
{
    public async Task<SpendingAnalyticsDto> GetSpendingAsync(Guid userId, string month, CancellationToken cancellationToken = default)
    {
        var selected = CalendarMonth.Parse(month);
        var count = Math.Min(6, (selected.Year - 1) * 12 + selected.Month);
        var first = selected.AddMonths(1 - count);
        var categories = await analytics.GetCategoriesAsync(userId, selected, cancellationToken);
        var totals = await analytics.GetMonthsAsync(userId, first, CalendarMonth.LastDay(selected), cancellationToken);
        var months = Enumerable.Range(0, count).Select(offset => first.AddMonths(offset)).Select(date =>
            new MonthlySpendingDto(CalendarMonth.Format(date), totals.SingleOrDefault(x => x.Year == date.Year && x.Month == date.Month)?.Expenses ?? 0m)).ToList();
        return new SpendingAnalyticsDto(CalendarMonth.Format(selected), categories.Sum(x => x.Expenses), categories, months);
    }
}
