using System.Globalization;
using System.Text;
using System.Text.Json;
using CsvHelper;
using CsvHelper.Configuration;

namespace Eelarveanaluutik.Api.Services;

public record ImportRowData(string Date, string Amount, string Type, string Description, string Category);
public record ParsedImportRow(int RowNumber, string RawData);

public interface ICsvImportParser
{
    Task<IReadOnlyList<ParsedImportRow>> ParseAsync(Stream stream, CancellationToken cancellationToken = default);
}

public class CsvImportParser : ICsvImportParser
{
    public const int MaxBytes = 2 * 1024 * 1024;
    public const int MaxRows = 10000;

    public async Task<IReadOnlyList<ParsedImportRow>> ParseAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxBytes) throw FileError("The CSV file must not exceed 2 MiB.");
            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }
        try
        {
            var text = new UTF8Encoding(false, true).GetString(buffer.GetBuffer(), 0, (int)buffer.Length).TrimStart('\uFEFF');
            using var reader = new StringReader(text);
            using var csv = new CsvReader(reader, new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                Delimiter = ",", DetectColumnCountChanges = true, MaxFieldSize = 8000,
                ExceptionMessagesContainRawData = false
            });
            if (!await csv.ReadAsync()) throw FileError("The CSV file is empty.");
            csv.ReadHeader();
            var headers = csv.HeaderRecord!.Select(x => x.Trim().ToLowerInvariant()).ToArray();
            string[] required = ["date", "amount", "type", "description"];
            if (headers.Distinct().Count() != headers.Length || required.Except(headers).Any() ||
                headers.Except(required.Append("category")).Any())
                throw FileError("Use date,amount,type,description and optionally category as CSV columns, without duplicates.");
            var result = new List<ParsedImportRow>();
            while (await csv.ReadAsync())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (result.Count == MaxRows) throw FileError("The CSV file must not contain more than 10000 data rows.");
                string Field(string name) => Array.IndexOf(headers, name) is var index && index >= 0 ? csv.GetField(index) ?? "" : "";
                var data = new ImportRowData(Field("date"), Field("amount"), Field("type"), Field("description"), Field("category"));
                var raw = JsonSerializer.Serialize(data);
                if (raw.Length > 10000) throw FileError("A CSV row is too long.");
                result.Add(new ParsedImportRow(csv.Parser.Row, raw));
            }
            if (result.Count == 0) throw FileError("The CSV file must contain at least one data row.");
            return result;
        }
        catch (DecoderFallbackException) { throw FileError("Save the CSV file using UTF-8 encoding."); }
        catch (CsvHelperException) { throw FileError("The CSV structure is invalid. Check commas, quotes and column counts."); }
    }

    public static RequestValidationException FileError(string message) => new(new Dictionary<string, string[]> { ["File"] = [message] });
}
