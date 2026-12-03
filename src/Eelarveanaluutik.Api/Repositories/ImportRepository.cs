using Eelarveanaluutik.Api.Data;
using Eelarveanaluutik.Api.Models;
using Microsoft.EntityFrameworkCore;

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
}
