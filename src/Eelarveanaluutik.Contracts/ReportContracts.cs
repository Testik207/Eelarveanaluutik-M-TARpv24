using System.ComponentModel.DataAnnotations;

namespace Eelarveanaluutik.Contracts;

public class MonthlyReportRequest
{
    [Required]
    public string Month { get; set; } = string.Empty;
}

public record MonthlyReportRunDto(string Month, int Created);
public record MonthlyReportDto(Guid Id, string Month, decimal Income, decimal Expenses, DateTime CreatedAtUtc)
{
    public decimal Balance => Income - Expenses;
}
