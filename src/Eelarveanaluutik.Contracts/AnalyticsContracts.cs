namespace Eelarveanaluutik.Contracts;

public record CategorySpendingDto(Guid CategoryId, string CategoryName, decimal Expenses);
public record MonthlySpendingDto(string Month, decimal Expenses);
public record SpendingAnalyticsDto(string Month, decimal TotalExpenses,
    IReadOnlyList<CategorySpendingDto> Categories, IReadOnlyList<MonthlySpendingDto> Months);
