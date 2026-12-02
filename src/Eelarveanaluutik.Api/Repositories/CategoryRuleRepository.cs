using Eelarveanaluutik.Api.Data;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Eelarveanaluutik.Api.Repositories;

public class CategoryRuleRepository(BudgetDbContext context) : ICategoryRuleRepository
{
    public async Task<IReadOnlyList<CategoryRule>> ListForUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await context.CategoryRules.AsNoTracking().Include(x => x.Category).Where(x => x.UserId == userId)
            .OrderByDescending(x => x.Priority).ThenByDescending(x => x.Keyword.Length).ThenBy(x => x.Id).ToListAsync(cancellationToken);

    public Task<CategoryRule?> GetForUserAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
        context.CategoryRules.Include(x => x.Category).SingleOrDefaultAsync(x => x.UserId == userId && x.Id == id, cancellationToken);

    public async Task AddAsync(CategoryRule rule, CancellationToken cancellationToken = default)
    {
        context.CategoryRules.Add(rule);
        await SaveAsync(cancellationToken);
    }
    public Task UpdateAsync(CategoryRule rule, CancellationToken cancellationToken = default) => SaveAsync(cancellationToken);
    public async Task DeleteAsync(CategoryRule rule, CancellationToken cancellationToken = default)
    {
        context.CategoryRules.Remove(rule);
        await SaveAsync(cancellationToken);
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try { await context.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new RecordNotFoundException(); }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
               { SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: "FK_CategoryRules_Categories_CategoryId_UserId" })
        {
            throw new RequestValidationException(new Dictionary<string, string[]> { ["CategoryId"] = ["Choose one of your categories."] });
        }
    }
}
