using Eelarveanaluutik.Api.Data;
using Eelarveanaluutik.Api.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Eelarveanaluutik.Api.Repositories;

public class BudgetRepository(BudgetDbContext context) : IBudgetRepository
{
    public Task<MonthlyBudget?> GetForMonthAsync(Guid userId, DateOnly month, CancellationToken cancellationToken = default) =>
        context.MonthlyBudgets.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == userId && x.Month == month, cancellationToken);

    public async Task<MonthlyBudget> SetAsync(Guid userId, DateOnly month, decimal amount, CancellationToken cancellationToken = default)
    {
        var budget = await context.MonthlyBudgets.SingleOrDefaultAsync(x => x.UserId == userId && x.Month == month, cancellationToken);
        if (budget is null)
        {
            budget = new MonthlyBudget { UserId = userId, Month = month };
            context.MonthlyBudgets.Add(budget);
        }
        budget.Amount = amount;
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
               { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_MonthlyBudgets_UserId_Month" })
        {
            // Another request may have created this month's budget at the same time.
            context.Entry(budget).State = EntityState.Detached;
            budget = await context.MonthlyBudgets.SingleAsync(x => x.UserId == userId && x.Month == month, cancellationToken);
            budget.Amount = amount;
            await context.SaveChangesAsync(cancellationToken);
        }
        return budget;
    }
}
