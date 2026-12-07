using Eelarveanaluutik.Api.Data;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Eelarveanaluutik.Api.Repositories;

public class ReportRepository(BudgetDbContext context) : IReportRepository
{
    public Task<int> CreateMonthlyAsync(DateOnly month, Guid? userId, DateTime createdAtUtc, CancellationToken cancellationToken = default)
    {
        var lastDay = CalendarMonth.LastDay(month);
        // The unique user/month index makes simultaneous runs and Worker retries idempotent.
        return context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "MonthlyReports" ("Id", "UserId", "Month", "TotalIncome", "TotalExpenses", "CreatedAtUtc")
            SELECT gen_random_uuid(), u."Id", {month},
                   COALESCE(SUM(t."Amount") FILTER (WHERE t."Type" = 'Income'), 0),
                   COALESCE(SUM(t."Amount") FILTER (WHERE t."Type" = 'Expense'), 0), {createdAtUtc}
            FROM "Users" AS u
            LEFT JOIN "Transactions" AS t ON t."UserId" = u."Id" AND t."Date" >= {month} AND t."Date" <= {lastDay}
            WHERE u."Role" IN ('User', 'Admin') AND ({userId}::uuid IS NULL OR u."Id" = {userId}::uuid)
            GROUP BY u."Id"
            ON CONFLICT ("UserId", "Month") DO NOTHING
            """, cancellationToken);
    }

    public Task<MonthlyReport?> GetForUserAsync(Guid userId, DateOnly month, CancellationToken cancellationToken = default) =>
        context.MonthlyReports.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == userId && x.Month == month, cancellationToken);
}
