using Eelarveanaluutik.Api.Data;
using Eelarveanaluutik.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Eelarveanaluutik.Api.Repositories;

public class ImportRepository(BudgetDbContext context) : IImportRepository
{
    public async Task AddAsync(CsvImport import, CancellationToken cancellationToken = default)
    {
        context.CsvImports.Add(import);
        await context.SaveChangesAsync(cancellationToken);
    }

    public Task<CsvImport?> GetForUserAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
        context.CsvImports.AsNoTracking().Where(x => x.UserId == userId && x.Id == id)
            .Include(x => x.Rows.Where(row => row.Status == ImportRowStatus.Failed).OrderBy(row => row.RowNumber).Take(50))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListPendingAsync(CancellationToken cancellationToken = default) =>
        await context.CsvImports.AsNoTracking().Where(x => x.Status == ImportStatus.Pending || x.Status == ImportStatus.Processing)
            .OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id).Take(20).Select(x => x.Id).ToListAsync(cancellationToken);

    public async Task<IImportBatch?> BeginBatchAsync(Guid id, int size, CancellationToken cancellationToken = default)
    {
        var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // Serialize requests for the same import. A retry sees only rows still pending after the previous commit.
            var import = await context.CsvImports.FromSqlInterpolated($"SELECT * FROM \"CsvImports\" WHERE \"Id\" = {id} FOR UPDATE")
                .SingleOrDefaultAsync(cancellationToken);
            if (import is null) { await transaction.DisposeAsync(); return null; }
            var terminal = import.Status is ImportStatus.Completed or ImportStatus.Failed;
            var rows = terminal ? new List<CsvImportRow>() : await context.CsvImportRows
                .Where(x => x.CsvImportId == id && x.UserId == import.UserId && x.Status == ImportRowStatus.Pending)
                .OrderBy(x => x.RowNumber).Take(size).ToListAsync(cancellationToken);
            // Hold categories until commit so a concurrent delete cannot invalidate newly imported transactions.
            var categories = rows.Count == 0 ? new List<Category>() : await context.Categories
                .FromSqlInterpolated($"SELECT * FROM \"Categories\" WHERE \"UserId\" = {import.UserId} ORDER BY \"Id\" FOR SHARE")
                .AsNoTracking().ToListAsync(cancellationToken);
            var rules = rows.Count == 0 ? new List<CategoryRule>() : await context.CategoryRules.AsNoTracking()
                .Where(x => x.UserId == import.UserId).ToListAsync(cancellationToken);
            return new ImportBatch(context, transaction, import, rows, categories, rules);
        }
        catch { await transaction.DisposeAsync(); throw; }
    }

    private sealed class ImportBatch(BudgetDbContext context, IDbContextTransaction transaction, CsvImport import,
        IReadOnlyList<CsvImportRow> rows, IReadOnlyList<Category> categories, IReadOnlyList<CategoryRule> rules) : IImportBatch
    {
        public CsvImport Import => import;
        public IReadOnlyList<CsvImportRow> Rows => rows;
        public IReadOnlyList<Category> Categories => categories;
        public IReadOnlyList<CategoryRule> Rules => rules;
        public void AddTransaction(Transaction record) => context.Transactions.Add(record);
        public async Task CommitAsync(CancellationToken cancellationToken = default)
        {
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
