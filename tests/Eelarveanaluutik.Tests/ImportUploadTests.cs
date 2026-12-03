using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Eelarveanaluutik.Tests;

[Trait("Category", "PostgreSQL")]
public class ImportUploadTests(PostgreSqlFixture fixture) : IClassFixture<PostgreSqlFixture>
{
    public const string Csv = "date,amount,type,description,category\n2026-12-03,12.50,Expense,Rimi Tallinn,\n2026-12-03,1000,Income,Salary,Palk\n";

    [PostgreSqlFact]
    public async Task UploadQueuesRowsAndReturnsAnOwnerOnlyLocationWithoutRawData()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var owner = await CrudTestHelper.CreateClientAsync(factory);
        using var other = await CrudTestHelper.CreateClientAsync(factory);
        using var response = await UploadAsync(owner, Csv, "C:\\temp\\sample.csv");
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var import = (await response.Content.ReadFromJsonAsync<ImportDto>())!;
        Assert.Equal("sample.csv", import.FileName);
        Assert.Equal("Pending", import.Status);
        Assert.Equal(2, import.TotalRows);
        Assert.Equal(0, import.ProcessedRows);
        Assert.Equal(0, import.ImportedRows);
        Assert.Empty(import.Errors);
        Assert.Null(import.CompletedAtUtc);
        var status = await owner.GetAsync(response.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, status.StatusCode);
        using var body = JsonDocument.Parse(await status.Content.ReadAsStringAsync());
        Assert.False(body.RootElement.TryGetProperty("userId", out _));
        Assert.DoesNotContain("rawData", body.RootElement.ToString());
        Assert.DoesNotContain("Rimi Tallinn", body.RootElement.ToString());
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/imports/{import.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/imports/{Guid.NewGuid()}")).StatusCode);
        var user = (await owner.GetFromJsonAsync<UserDto>("/api/auth/me"))!;
        await using var context = fixture.CreateContext();
        var rows = await context.CsvImportRows.Where(x => x.CsvImportId == import.Id).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, row => { Assert.Equal(user.Id, row.UserId); Assert.Equal(ImportRowStatus.Pending, row.Status); });
        Assert.Equal(new[] { 2, 3 }, rows.OrderBy(x => x.RowNumber).Select(x => x.RowNumber));
        Assert.Equal(0, await context.Transactions.CountAsync(x => x.UserId == user.Id));
    }

    [PostgreSqlFact]
    public async Task InvalidUploadsDoNotCreatePartialImports()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        foreach (var (csv, name) in new[] { ("", "file.csv"), (Csv, "file.txt"), ("wrong,headers\na,b", "file.csv"), (new string('a', 2 * 1024 * 1024 + 1), "file.csv") })
        {
            using var response = await UploadAsync(client, csv, name);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.NotEmpty(problem.RootElement.GetProperty("errors").GetProperty("File").EnumerateArray());
        }
        using var missing = await client.PostAsync("/api/imports", new MultipartFormDataContent());
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        var user = (await client.GetFromJsonAsync<UserDto>("/api/auth/me"))!;
        await using var context = fixture.CreateContext();
        Assert.Equal(0, await context.CsvImports.CountAsync(x => x.UserId == user.Id));
    }

    [PostgreSqlFact]
    public async Task UserAndAdminCanUploadButAnonymousAndServiceCannot()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var anonymous = factory.CreateClient();
        using var worker = await CrudTestHelper.CreateClientAsync(factory, UserRole.Service);
        using var admin = await CrudTestHelper.CreateClientAsync(factory, UserRole.Admin);
        Assert.Equal(HttpStatusCode.Unauthorized, (await UploadAsync(anonymous, Csv)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await UploadAsync(worker, Csv)).StatusCode);
        var uploaded = await UploadAsync(admin, Csv);
        Assert.Equal(HttpStatusCode.Accepted, uploaded.StatusCode);
        var import = (await uploaded.Content.ReadFromJsonAsync<ImportDto>())!;
        Assert.Equal(HttpStatusCode.Forbidden, (await worker.GetAsync($"/api/imports/{import.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/imports/{import.Id}")).StatusCode);
    }

    [PostgreSqlFact]
    public async Task SwaggerDescribesTheMultipartUpload()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        using var json = JsonDocument.Parse(await client.GetStringAsync("/swagger/v1/swagger.json"));
        var upload = json.RootElement.GetProperty("paths").GetProperty("/api/imports").GetProperty("post");
        Assert.True(upload.GetProperty("requestBody").GetProperty("content").TryGetProperty("multipart/form-data", out _));
        Assert.True(upload.GetProperty("responses").TryGetProperty("202", out _));
    }

    internal static async Task<HttpResponseMessage> UploadAsync(HttpClient client, string csv, string name = "sample.csv")
    {
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(csv)), "file", name);
        return await client.PostAsync("/api/imports", content);
    }
}
