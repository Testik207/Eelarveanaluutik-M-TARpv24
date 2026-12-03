using System.Text;
using System.Text.Json;
using Eelarveanaluutik.Api.Repositories;
using Eelarveanaluutik.Api.Services;
using Moq;

namespace Eelarveanaluutik.Tests;

public class CsvImportParserTests
{
    [Fact]
    public async Task ReadsBomReorderedHeadersQuotesCommasAndMultilineDescriptions()
    {
        var csv = "\uFEFFdescription, TYPE ,amount,date,category\r\n\"Rimi, \"\"Tallinn\"\"\nfood\",Expense,12.50,2026-12-03,Toit\r\n";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        var row = Assert.Single(await new CsvImportParser().ParseAsync(stream));
        var data = JsonSerializer.Deserialize<ImportRowData>(row.RawData)!;
        Assert.Equal(2, row.RowNumber);
        Assert.Equal("Rimi, \"Tallinn\"\nfood", data.Description);
        Assert.Equal("Expense", data.Type);
        Assert.Equal("12.50", data.Amount);
        Assert.Equal("Toit", data.Category);
    }

    [Theory]
    [InlineData("")]
    [InlineData("date,amount,type,description\n")]
    [InlineData("date,amount,type,wrong\n2026-12-03,12,Expense,Rimi")]
    [InlineData("date,amount,type,description,DATE\n2026-12-03,12,Expense,Rimi,2026-12-03")]
    [InlineData("date,amount,type,description\n2026-12-03,12,Expense,Rimi,extra")]
    [InlineData("date,amount,type,description\n2026-12-03,12,Expense")]
    [InlineData("date,amount,type,description\n2026-12-03,12,Expense,\"broken\"quote")]
    public async Task RejectsInvalidStructureWithoutQueuingRows(string csv)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        await Assert.ThrowsAsync<RequestValidationException>(() => new CsvImportParser().ParseAsync(stream));
    }

    [Fact]
    public async Task AcceptsRowsWithInvalidValuesForLaterBatchValidation()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("date,amount,type,description\nwrong,-1,Other,\n"));
        var row = Assert.Single(await new CsvImportParser().ParseAsync(stream));
        Assert.Equal("wrong", JsonSerializer.Deserialize<ImportRowData>(row.RawData)!.Date);
    }

    [Fact]
    public async Task EnforcesByteAndRowLimitsAndUtf8Encoding()
    {
        foreach (var bytes in new[] { new byte[CsvImportParser.MaxBytes + 1], new byte[] { 0xff, 0xfe, 0xff } })
        {
            using var stream = new MemoryStream(bytes);
            await Assert.ThrowsAsync<RequestValidationException>(() => new CsvImportParser().ParseAsync(stream));
        }
        var rowText = "2026-12-03,1,Expense,Rimi\n";
        using var tooMany = new MemoryStream(Encoding.UTF8.GetBytes("date,amount,type,description\n" + string.Concat(Enumerable.Repeat(rowText, CsvImportParser.MaxRows + 1))));
        await Assert.ThrowsAsync<RequestValidationException>(() => new CsvImportParser().ParseAsync(tooMany));
    }

    [Fact]
    public async Task UploadServiceChecksFileMetadataBeforeReadingOrSaving()
    {
        var repository = new Mock<IImportRepository>(MockBehavior.Strict);
        var parser = new Mock<ICsvImportParser>(MockBehavior.Strict);
        var service = new ImportService(repository.Object, parser.Object);
        using var stream = new MemoryStream();
        foreach (var (name, length) in new[] { ("file.txt", 10L), ("file.csv", 0L), ("file.csv", (long)CsvImportParser.MaxBytes + 1) })
            await Assert.ThrowsAsync<RequestValidationException>(() => service.UploadAsync(Guid.NewGuid(), name, length, stream));
        repository.VerifyNoOtherCalls();
        parser.VerifyNoOtherCalls();
    }
}
