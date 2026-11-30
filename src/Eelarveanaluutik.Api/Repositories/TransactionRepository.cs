using Eelarveanaluutik.Api.Data;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Eelarveanaluutik.Api.Repositories;

public class TransactionRepository(BudgetDbContext context) : ITransactionRepository
{
    public async Task<IReadOnlyList<Transaction>> ListForUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await context.Transactions.AsNoTracking().Include(x => x.Category).Where(x => x.UserId == userId)
            .OrderByDescending(x => x.Date).ThenBy(x => x.Id).ToListAsync(cancellationToken);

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
