namespace Eelarveanaluutik.Contracts;

public record ImportErrorDto(int RowNumber, string Message);
public record PendingImportDto(Guid Id);

public record ImportDto(Guid Id, string FileName, string Status, int TotalRows, int ProcessedRows,
    int FailedRows, DateTime CreatedAtUtc, DateTime? CompletedAtUtc, IReadOnlyList<ImportErrorDto> Errors)
{
    public int ImportedRows => ProcessedRows - FailedRows;
    public bool HasMoreErrors => FailedRows > Errors.Count;
}
