namespace Eelarveanaluutik.Contracts;

public record CategorySpendingDto(Guid CategoryId, string CategoryName, decimal Expenses);
public record MonthlySpendingDto(string Month, decimal Expenses);
public record SpendingAnalyticsDto(string Month, decimal TotalExpenses,
    IReadOnlyList<CategorySpendingDto> Categories, IReadOnlyList<MonthlySpendingDto> Months);

public record ExpenseForecastDto(string Month, decimal? Amount, int AvailableMonths, int RequiredMonths,
    IReadOnlyList<MonthlySpendingDto> Basis)
{
    public bool HasEnoughHistory => AvailableMonths >= RequiredMonths && Amount is not null;
}
