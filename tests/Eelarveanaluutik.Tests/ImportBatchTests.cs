using System.Net;
using System.Net.Http.Json;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Repositories;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace Eelarveanaluutik.Tests;

[Trait("Category", "PostgreSQL")]
public class ImportBatchTests(PostgreSqlFixture fixture) : IClassFixture<PostgreSqlFixture>
{
    [PostgreSqlFact]
    public async Task ProcessesSuccessiveBatchesWithRulesExplicitCategoriesAndRowErrors()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var owner = await CrudTestHelper.CreateClientAsync(factory);
        using var other = await CrudTestHelper.CreateClientAsync(factory);
        using var worker = await CrudTestHelper.CreateClientAsync(factory, UserRole.Service);
        var food = await CrudTestHelper.CreateCategoryAsync(owner, "Toit");
        var pay = await CrudTestHelper.CreateCategoryAsync(owner, "Palk");
        await owner.PostAsJsonAsync("/api/category-rules", new { keyword = "Rimi", categoryId = food.Id, priority = 10 });
        var foreign = await CrudTestHelper.CreateCategoryAsync(other, "Foreign");
        await other.PostAsJsonAsync("/api/category-rules", new { keyword = "Unknown", categoryId = foreign.Id, priority = 100 });
        var csv = "date,amount,type,description,category\n2026-12-03,12.50,Expense,RIMI Tallinn,\n2026-12-03,1000,income,Salary, palk \nwrong,10,Expense,Bad date,Toit\n2026-12-03,5,Expense,Unknown,\n2026-12-03,5,Expense,Other,Foreign\n";
        var import = await UploadAsync(owner, csv);
        Assert.Contains((await worker.GetFromJsonAsync<List<PendingImportDto>>("/api/imports/pending"))!, x => x.Id == import.Id);
        var first = await ProcessAsync(worker, import.Id, 2);
        Assert.Equal("Processing", first.Status);
        Assert.Equal(2, first.ProcessedRows);
        Assert.Equal(2, first.ImportedRows);
        Assert.Equal(0, first.FailedRows);
        Assert.Null(first.CompletedAtUtc);
        var completed = await ProcessAsync(worker, import.Id, 100);
        Assert.Equal("Completed", completed.Status);
        Assert.Equal(5, completed.ProcessedRows);
        Assert.Equal(3, completed.FailedRows);
        Assert.Equal(2, completed.ImportedRows);
        Assert.NotNull(completed.CompletedAtUtc);
        Assert.Equal(new[] { 4, 5, 6 }, completed.Errors.Select(x => x.RowNumber));
        var status = (await owner.GetFromJsonAsync<ImportDto>($"/api/imports/{import.Id}"))!;
        Assert.Equal(completed.Errors, status.Errors);
        var repeated = await ProcessAsync(worker, import.Id, 100);
        Assert.Equal(completed.ProcessedRows, repeated.ProcessedRows);
        Assert.Equal(completed.CompletedAtUtc, repeated.CompletedAtUtc);
        Assert.Equal(completed.Errors, repeated.Errors);
        Assert.DoesNotContain((await worker.GetFromJsonAsync<List<PendingImportDto>>("/api/imports/pending"))!, x => x.Id == import.Id);
        var transactions = (await owner.GetFromJsonAsync<PageResult<TransactionDto>>("/api/transactions"))!.Items;
        Assert.Equal(2, transactions.Count);
        Assert.Equal(food.Id, transactions.Single(x => x.Description == "RIMI Tallinn").CategoryId);
        Assert.Equal(pay.Id, transactions.Single(x => x.Type == "Income").CategoryId);
        Assert.Empty((await other.GetFromJsonAsync<PageResult<TransactionDto>>("/api/transactions"))!.Items);
    }

    [PostgreSqlFact]
    public async Task LimitsBatchSizeAndConcurrentRequestsNeverDuplicateRows()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var owner = await CrudTestHelper.CreateClientAsync(factory);
        using var worker = await CrudTestHelper.CreateClientAsync(factory, UserRole.Service);
        await CrudTestHelper.CreateCategoryAsync(owner, "Food");
        var csv = "date,amount,type,description,category\n" + string.Concat(Enumerable.Range(1, 205).Select(i => $"2026-12-03,1,Expense,Row {i},Food\n"));
        var import = await UploadAsync(owner, csv);
        var first = await ProcessAsync(worker, import.Id, 100);
        Assert.Equal(100, first.ProcessedRows);
        Assert.Equal("Processing", first.Status);
        var responses = await Task.WhenAll(ProcessAsync(worker, import.Id, 100), ProcessAsync(worker, import.Id, 100), ProcessAsync(worker, import.Id, 100));
        Assert.All(responses, response => Assert.InRange(response.ProcessedRows, 200, 205));
        var status = (await owner.GetFromJsonAsync<ImportDto>($"/api/imports/{import.Id}"))!;
        Assert.Equal(205, status.ProcessedRows);
        Assert.Equal("Completed", status.Status);
        await using var context = fixture.CreateContext();
        var rows = await context.CsvImportRows.Where(x => x.CsvImportId == import.Id).Select(x => x.Id).ToListAsync();
        var transactions = await context.Transactions.Where(x => x.CsvImportRowId != null && rows.Contains(x.CsvImportRowId.Value)).ToListAsync();
        Assert.Equal(205, transactions.Count);
        Assert.Equal(205, transactions.Select(x => x.CsvImportRowId).Distinct().Count());
    }

    [PostgreSqlFact]
    public async Task FailedDatabaseSaveRollsBackRowsProgressAndTransactionsAndCanBeRetried()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var owner = await CrudTestHelper.CreateClientAsync(factory);
        using var worker = await CrudTestHelper.CreateClientAsync(factory, UserRole.Service);
        await CrudTestHelper.CreateCategoryAsync(owner, "Food");
        var import = await UploadAsync(owner, "date,amount,type,description,category\n2026-12-03,1,Expense,Reject,Food\n");
        await using var context = fixture.CreateContext();
        await context.Database.ExecuteSqlRawAsync("ALTER TABLE \"Transactions\" ADD CONSTRAINT \"CK_Test_Reject\" CHECK (\"Description\" <> 'Reject')");
        try
        {
            var response = await worker.PostAsync($"/api/imports/{import.Id}/process-batch", null);
            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            var status = (await owner.GetFromJsonAsync<ImportDto>($"/api/imports/{import.Id}"))!;
            Assert.Equal("Pending", status.Status);
            Assert.Equal(0, status.ProcessedRows);
            Assert.Equal(ImportRowStatus.Pending, (await context.CsvImportRows.SingleAsync(x => x.CsvImportId == import.Id)).Status);
            Assert.Equal(0, await context.Transactions.CountAsync(x => x.CsvImportRowId == context.CsvImportRows.Where(row => row.CsvImportId == import.Id).Select(row => row.Id).First()));
        }
        finally { await context.Database.ExecuteSqlRawAsync("ALTER TABLE \"Transactions\" DROP CONSTRAINT \"CK_Test_Reject\""); }
        Assert.Equal(1, (await ProcessAsync(worker, import.Id, 100)).ImportedRows);
    }

    [PostgreSqlFact]
    public async Task OwnerStatusReturnsAtMostFiftyErrorsAndSignalsMoreErrors()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var owner = await CrudTestHelper.CreateClientAsync(factory);
        using var worker = await CrudTestHelper.CreateClientAsync(factory, UserRole.Service);
        var import = await UploadAsync(owner, "date,amount,type,description\n" + string.Concat(Enumerable.Repeat("bad,1,Expense,Invalid\n", 60)));
        var result = await ProcessAsync(worker, import.Id, 100);
        Assert.Equal(60, result.FailedRows);
        Assert.Equal(50, result.Errors.Count);
        Assert.True(result.HasMoreErrors);
        Assert.Equal("Completed", result.Status);
    }

    [PostgreSqlFact]
    public async Task OnlyServiceCanReadQueueAndProcessBatches()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var owner = await CrudTestHelper.CreateClientAsync(factory);
        using var admin = await CrudTestHelper.CreateClientAsync(factory, UserRole.Admin);
        using var anonymous = factory.CreateClient();
        using var worker = await CrudTestHelper.CreateClientAsync(factory, UserRole.Service);
        var import = await UploadAsync(owner, ImportUploadTests.Csv);
        foreach (var (client, expected) in new[] { (owner, HttpStatusCode.Forbidden), (admin, HttpStatusCode.Forbidden), (anonymous, HttpStatusCode.Unauthorized) })
        {
            Assert.Equal(expected, (await client.GetAsync("/api/imports/pending")).StatusCode);
            Assert.Equal(expected, (await client.PostAsync($"/api/imports/{import.Id}/process-batch", null)).StatusCode);
        }
        foreach (var size in new[] { "0", "101", "-1", "abc" })
            Assert.Equal(HttpStatusCode.BadRequest, (await worker.PostAsync($"/api/imports/{import.Id}/process-batch?size={size}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await worker.PostAsync($"/api/imports/{Guid.NewGuid()}/process-batch", null)).StatusCode);
    }

    private static async Task<ImportDto> UploadAsync(HttpClient owner, string csv)
    {
        var response = await ImportUploadTests.UploadAsync(owner, csv);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ImportDto>())!;
    }
    private static async Task<ImportDto> ProcessAsync(HttpClient worker, Guid import, int size)
    {
        var response = await worker.PostAsync($"/api/imports/{import}/process-batch?size={size}", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ImportDto>())!;
    }
}

public class ImportRowValidatorTests
{
    [Theory]
    [InlineData("2026-02-30", "10", "Expense", "Food", "Toit")]
    [InlineData("2026-12-03", "-1", "Expense", "Food", "Toit")]
    [InlineData("2026-12-03", "0", "Expense", "Food", "Toit")]
    [InlineData("2026-12-03", "1.001", "Expense", "Food", "Toit")]
    [InlineData("2026-12-03", "1,50", "Expense", "Food", "Toit")]
    [InlineData("2026-12-03", "10", "0", "Food", "Toit")]
    [InlineData("2026-12-03", "10", "Expense", " ", "Toit")]
    public void RejectsInvalidValues(string date, string amount, string type, string description, string category) =>
        Assert.Throws<ArgumentException>(() => ImportRowValidator.Parse(new ImportRowData(date, amount, type, description, category)));

    [Fact]
    public async Task RejectsInvalidBatchSizeBeforeOpeningATransaction()
    {
        var imports = new Mock<IImportRepository>(MockBehavior.Strict);
        await Assert.ThrowsAsync<RequestValidationException>(() => new ImportProcessor(imports.Object, Mock.Of<Eelarveanaluutik.Api.Live.IImportNotifier>()).ProcessBatchAsync(Guid.NewGuid(), 101));
        imports.VerifyNoOtherCalls();
    }
}
