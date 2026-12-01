using System.Net;
using System.Net.Http.Json;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Repositories;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Moq;

namespace Eelarveanaluutik.Tests;

[Trait("Category", "PostgreSQL")]
public class TransactionQueryTests(PostgreSqlFixture fixture) : IClassFixture<PostgreSqlFixture>
{
    [PostgreSqlFact]
    public async Task FiltersSortingAndPagesWorkTogetherWithoutLeakingOtherUsersRecords()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var owner = await CrudTestHelper.CreateClientAsync(factory);
        var category = await SeedAsync(owner);
        using var other = await CrudTestHelper.CreateClientAsync(factory);
        await SeedAsync(other);
        var query = $"/api/transactions?from=2026-12-01&to=2026-12-10&category={category}&search=RIMI&sortBy=amount&sortDirection=desc&pageSize=2";
        var first = (await owner.GetFromJsonAsync<PageResult<TransactionDto>>(query))!;
        Assert.Equal(3, first.TotalCount);
        Assert.Equal(2, first.TotalPages);
        Assert.Equal(1, first.Page);
        Assert.Equal(2, first.PageSize);
        Assert.Equal(new[] { 60m, 20m }, first.Items.Select(x => x.Amount));
        var second = (await owner.GetFromJsonAsync<PageResult<TransactionDto>>(query + "&page=2"))!;
        Assert.Equal(10m, Assert.Single(second.Items).Amount);
        var withoutCategory = (await owner.GetFromJsonAsync<PageResult<TransactionDto>>("/api/transactions?from=2026-12-01&to=2026-12-10&search=rimi"))!;
        Assert.Equal(3, withoutCategory.TotalCount);
        var foreign = (await owner.GetFromJsonAsync<PageResult<TransactionDto>>($"/api/transactions?category={Guid.NewGuid()}"))!;
        Assert.Empty(foreign.Items);
        Assert.Equal(0, foreign.TotalCount);
        Assert.Equal(0, foreign.TotalPages);
    }

    [PostgreSqlFact]
    public async Task SearchTreatsLikeWildcardsAsLiteralCharacters()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        await SeedAsync(client);
        foreach (var search in new[] { "%", "_", "\\" })
        {
            var result = (await client.GetFromJsonAsync<PageResult<TransactionDto>>("/api/transactions?search=" + Uri.EscapeDataString(search)))!;
            Assert.Equal(1, result.TotalCount);
            Assert.Contains("10%_sale", Assert.Single(result.Items).Description);
        }
    }

    [PostgreSqlFact]
    public async Task PaginationIsStableAndSupportsPagesBeyondTheLastResult()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        await SeedAsync(client);
        var ids = new List<Guid>();
        for (var page = 1; page <= 3; page++)
        {
            var path = $"/api/transactions?from=2026-11-01&pageSize=2&page={page}";
            var result = (await client.GetFromJsonAsync<PageResult<TransactionDto>>(path))!;
            var repeated = (await client.GetFromJsonAsync<PageResult<TransactionDto>>(path))!;
            Assert.Equal(result.Items.Select(x => x.Id), repeated.Items.Select(x => x.Id));
            ids.AddRange(result.Items.Select(x => x.Id));
        }
        Assert.Equal(6, ids.Distinct().Count());
        var outside = (await client.GetFromJsonAsync<PageResult<TransactionDto>>("/api/transactions?page=99&pageSize=2"))!;
        Assert.Empty(outside.Items);
        Assert.Equal(6, outside.TotalCount);
        Assert.Equal(99, outside.Page);
    }

    [PostgreSqlFact]
    public async Task AllSupportedSortFieldsWorkInBothDirections()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        await SeedAsync(client);
        foreach (var sort in new[] { "date", "amount", "description" })
        {
            var ascending = (await client.GetFromJsonAsync<PageResult<TransactionDto>>($"/api/transactions?sortBy={sort}&sortDirection=asc"))!;
            var descending = (await client.GetFromJsonAsync<PageResult<TransactionDto>>($"/api/transactions?sortBy={sort}&sortDirection=desc"))!;
            if (sort == "date") Assert.Equal(ascending.Items.Select(x => x.Date).Reverse(), descending.Items.Select(x => x.Date));
            if (sort == "amount") Assert.Equal(ascending.Items.Select(x => x.Amount).Reverse(), descending.Items.Select(x => x.Amount));
            if (sort == "description") Assert.Equal(ascending.Items.Select(x => x.Description).Reverse(), descending.Items.Select(x => x.Description));
        }
    }

    [PostgreSqlFact]
    public async Task InvalidQueryParametersReturnValidationProblems()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        foreach (var query in new[]
        {
            "from=2026-12-20&to=2026-12-01", "from=not-a-date", "to=2026-02-30",
            "page=0", "page=-1", "page=abc", "pageSize=0", "pageSize=101",
            "page=2147483647&pageSize=100", "sortBy=password", "sortDirection=up",
            "category=" + Guid.Empty, "search=" + new string('a', 201)
        })
        {
            var response = await client.GetAsync("/api/transactions?" + query);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        }
    }

    private async Task<Guid> SeedAsync(HttpClient client)
    {
        var user = (await client.GetFromJsonAsync<UserDto>("/api/auth/me"))!;
        var food = await CrudTestHelper.CreateCategoryAsync(client);
        var transport = await CrudTestHelper.CreateCategoryAsync(client, "Transport");
        await using var context = fixture.CreateContext();
        var values = new[]
        {
            (food.Id, new DateOnly(2026, 12, 1), 10m, "Rimi bread"),
            (food.Id, new DateOnly(2026, 12, 10), 20m, "rImI lunch"),
            (food.Id, new DateOnly(2026, 12, 10), 30m, "Salary"),
            (transport.Id, new DateOnly(2026, 12, 20), 40m, "Bus"),
            (food.Id, new DateOnly(2026, 11, 30), 50m, "Rimi previous month"),
            (food.Id, new DateOnly(2026, 12, 10), 60m, "Rimi 10%_sale\\shop")
        };
        foreach (var (category, date, amount, description) in values)
            context.Transactions.Add(new Transaction { UserId = user.Id, CategoryId = category, Date = date, Amount = amount, Description = description, Type = TransactionType.Expense });
        await context.SaveChangesAsync();
        return food.Id;
    }
}

public class TransactionQueryValidationTests
{
    [Fact]
    public async Task ServiceRejectsAnInvalidRangeBeforeQueryingTheDatabase()
    {
        var transactions = new Mock<ITransactionRepository>(MockBehavior.Strict);
        var categories = new Mock<ICategoryRepository>(MockBehavior.Strict);
        var service = new TransactionService(transactions.Object, categories.Object);
        await Assert.ThrowsAsync<RequestValidationException>(() => service.ListAsync(Guid.NewGuid(), new TransactionQuery
        {
            From = new DateOnly(2026, 12, 2), To = new DateOnly(2026, 12, 1)
        }));
        transactions.VerifyNoOtherCalls();
    }
}
