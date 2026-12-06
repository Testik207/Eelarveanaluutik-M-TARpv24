using System.Text.Json;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Repositories;
using Eelarveanaluutik.Contracts;
using Eelarveanaluutik.Api.Live;

namespace Eelarveanaluutik.Api.Services;

public class ImportProcessor(IImportRepository imports, IImportNotifier notifier) : IImportProcessor
{
    public async Task<IReadOnlyList<PendingImportDto>> ListPendingAsync(CancellationToken cancellationToken = default) =>
        (await imports.ListPendingAsync(cancellationToken)).Select(id => new PendingImportDto(id)).ToList();

    public async Task<ImportDto> ProcessBatchAsync(Guid id, int size, CancellationToken cancellationToken = default)
    {
        if (size is < 1 or > 100) throw new RequestValidationException(new Dictionary<string, string[]> { ["Size"] = ["Batch size must be between 1 and 100."] });
        await using var batch = await imports.BeginBatchAsync(id, size, cancellationToken) ?? throw new RecordNotFoundException();
        var import = batch.Import;
        if (import.Status is ImportStatus.Completed or ImportStatus.Failed)
            return ImportService.ToDto(await imports.GetForUserAsync(import.UserId, import.Id, cancellationToken) ?? throw new RecordNotFoundException());
        foreach (var row in batch.Rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var data = JsonSerializer.Deserialize<ImportRowData>(row.RawData) ?? throw new JsonException();
                var parsed = ImportRowValidator.Parse(data);
                var category = parsed.Category.Length > 0
                    ? batch.Categories.SingleOrDefault(x => x.NormalizedName == parsed.Category.ToUpperInvariant())
                    : batch.Categories.SingleOrDefault(x => x.Id == CategoryRuleMatcher.Match(batch.Rules, parsed.Description)?.CategoryId);
                if (category is null) throw new ArgumentException(parsed.Category.Length > 0
                    ? "Category not found. Choose an existing category name."
                    : "No matching category rule. Set a category or create a rule.");
                batch.AddTransaction(new Transaction { UserId = import.UserId, CsvImportRowId = row.Id, CategoryId = category.Id,
                    Date = parsed.Date, Amount = parsed.Amount, Type = parsed.Type, Description = parsed.Description });
                row.Status = ImportRowStatus.Completed;
            }
            catch (Exception error) when (error is JsonException or ArgumentException)
            {
                row.Status = ImportRowStatus.Failed;
                row.ErrorMessage = error is JsonException ? "The stored CSV row is invalid." : error.Message;
                import.FailedRows++;
            }
            import.ProcessedRows++;
        }
        import.Status = import.ProcessedRows == import.TotalRows ? ImportStatus.Completed : ImportStatus.Processing;
        if (import.Status == ImportStatus.Completed) import.CompletedAtUtc = DateTime.UtcNow;
        await batch.CommitAsync(cancellationToken);
        // Return the same bounded error list as GET /api/imports/{id}, after the transaction commits.
        var result = ImportService.ToDto(await imports.GetForUserAsync(import.UserId, import.Id, cancellationToken) ?? throw new RecordNotFoundException());
        await notifier.PublishAsync(import.UserId, result);
        return result;
    }
}
