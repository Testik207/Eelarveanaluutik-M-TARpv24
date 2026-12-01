using Eelarveanaluutik.Api.Data;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Eelarveanaluutik.Api.Repositories;

public class TransactionRepository(BudgetDbContext context) : ITransactionRepository
{
    public async Task<TransactionTotals> GetTotalsForMonthAsync(Guid userId, DateOnly month, CancellationToken cancellationToken = default)
    {
        var lastDay = new DateOnly(month.Year, month.Month, DateTime.DaysInMonth(month.Year, month.Month));
        return await context.Transactions.AsNoTracking()
            .Where(x => x.UserId == userId && x.Date >= month && x.Date <= lastDay)
            .GroupBy(_ => 1)
            .Select(group => new TransactionTotals(
                group.Sum(x => x.Type == TransactionType.Income ? x.Amount : 0),
                group.Sum(x => x.Type == TransactionType.Expense ? x.Amount : 0)))
            .SingleOrDefaultAsync(cancellationToken) ?? new TransactionTotals(0, 0);
    }

    public async Task<PageResult<Transaction>> ListForUserAsync(Guid userId, TransactionQuery query, CancellationToken cancellationToken = default)
    {
        var records = context.Transactions.AsNoTracking().Where(x => x.UserId == userId);
        if (query.From is { } from) records = records.Where(x => x.Date >= from);
        if (query.To is { } to) records = records.Where(x => x.Date <= to);
        if (query.Category is { } category) records = records.Where(x => x.CategoryId == category);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
            records = records.Where(x => EF.Functions.ILike(x.Description, "%" + search + "%", "\\"));
        }
        var count = await records.CountAsync(cancellationToken);
        var ordered = (query.SortBy, query.SortDirection) switch
        {
            ("amount", "asc") => records.OrderBy(x => x.Amount),
            ("amount", "desc") => records.OrderByDescending(x => x.Amount),
            ("description", "asc") => records.OrderBy(x => x.Description),
            ("description", "desc") => records.OrderByDescending(x => x.Description),
            ("date", "asc") => records.OrderBy(x => x.Date),
            _ => records.OrderByDescending(x => x.Date)
        };
        var items = await ordered.ThenBy(x => x.Id).Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Include(x => x.Category).ToListAsync(cancellationToken);
        return new PageResult<Transaction>(items, count, query.Page, query.PageSize);
    }

    public Task<Transaction?> GetForUserAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
        context.Transactions.Include(x => x.Category).SingleOrDefaultAsync(x => x.UserId == userId && x.Id == id, cancellationToken);

    public async Task AddAsync(Transaction transaction, CancellationToken cancellationToken = default)
    {
        context.Transactions.Add(transaction);
        await SaveAsync(cancellationToken);
    }

    public Task UpdateAsync(Transaction transaction, CancellationToken cancellationToken = default) => SaveAsync(cancellationToken);

    public async Task DeleteAsync(Transaction transaction, CancellationToken cancellationToken = default)
    {
        context.Transactions.Remove(transaction);
        await SaveAsync(cancellationToken);
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new RecordNotFoundException();
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
               { SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: "FK_Transactions_Categories_CategoryId_UserId" })
        {
            throw new RequestValidationException(new Dictionary<string, string[]>
            {
                ["CategoryId"] = ["Choose one of your categories."]
            });
        }
    }
}
