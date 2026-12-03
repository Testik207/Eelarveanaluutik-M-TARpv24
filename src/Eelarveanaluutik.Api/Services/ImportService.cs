using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Repositories;
using Eelarveanaluutik.Contracts;

namespace Eelarveanaluutik.Api.Services;

public class ImportService(IImportRepository imports, ICsvImportParser parser) : IImportService
{
    public async Task<ImportDto> UploadAsync(Guid userId, string fileName, long length, Stream stream, CancellationToken cancellationToken = default)
    {
        var safeName = Path.GetFileName(fileName.Replace('\\', '/'));
        if (safeName.Length > 255 || !string.Equals(Path.GetExtension(safeName), ".csv", StringComparison.OrdinalIgnoreCase))
            throw CsvImportParser.FileError("Choose a CSV file with a name of at most 255 characters.");
        if (length <= 0 || length > CsvImportParser.MaxBytes) throw CsvImportParser.FileError("The CSV file must contain data and not exceed 2 MiB.");
        var rows = await parser.ParseAsync(stream, cancellationToken);
        var import = new CsvImport { UserId = userId, OriginalFileName = safeName, TotalRows = rows.Count };
        foreach (var row in rows)
            import.Rows.Add(new CsvImportRow { UserId = userId, CsvImportId = import.Id, RowNumber = row.RowNumber, RawData = row.RawData });
        await imports.AddAsync(import, cancellationToken);
        return ToDto(import);
    }

    public async Task<ImportDto> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
        ToDto(await imports.GetForUserAsync(userId, id, cancellationToken) ?? throw new RecordNotFoundException());

    public static ImportDto ToDto(CsvImport import) => new(import.Id, import.OriginalFileName, import.Status.ToString(),
        import.TotalRows, import.ProcessedRows, import.FailedRows, import.CreatedAtUtc, import.CompletedAtUtc,
        import.Rows.Where(x => x.Status == ImportRowStatus.Failed).OrderBy(x => x.RowNumber).Take(50)
            .Select(x => new ImportErrorDto(x.RowNumber, x.ErrorMessage ?? "The row could not be imported.")).ToList());
}
