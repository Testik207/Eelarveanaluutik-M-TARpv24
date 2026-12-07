using Eelarveanaluutik.Api.Repositories;
using Eelarveanaluutik.Contracts;

namespace Eelarveanaluutik.Api.Services;

public class AnalyticsService(IAnalyticsRepository analytics, TimeProvider time) : IAnalyticsService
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

    public async Task<ExpenseForecastDto> GetForecastAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        const int required = 3;
        var now = time.GetUtcNow();
        var current = new DateOnly(now.Year, now.Month, 1);
        var earliest = await analytics.GetFirstTransactionDateAsync(userId, current, cancellationToken);
        var available = earliest is null ? 0 : Math.Clamp((current.Year - earliest.Value.Year) * 12 + current.Month - earliest.Value.Month, 0, required);
        var basis = new List<MonthlySpendingDto>();
        if (available > 0)
        {
            var first = current.AddMonths(-available);
            var totals = await analytics.GetMonthsAsync(userId, first, current.AddDays(-1), cancellationToken);
            for (var index = 0; index < available; index++)
            {
                var date = first.AddMonths(index);
                basis.Add(new MonthlySpendingDto(CalendarMonth.Format(date), totals.SingleOrDefault(x => x.Year == date.Year && x.Month == date.Month)?.Expenses ?? 0m));
            }
        }
        decimal? amount = available == required ? decimal.Round(basis.Sum(x => x.Expenses) / required, 2, MidpointRounding.AwayFromZero) : null;
        return new ExpenseForecastDto(CalendarMonth.Format(current.AddMonths(1)), amount, available, required, basis);
    }
}
