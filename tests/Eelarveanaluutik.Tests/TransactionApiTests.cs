using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Contracts;

namespace Eelarveanaluutik.Tests;

[Trait("Category", "PostgreSQL")]
public class TransactionApiTests(PostgreSqlFixture fixture) : IClassFixture<PostgreSqlFixture>
{
    [PostgreSqlFact]
    public async Task UserCanCreateReadUpdateAndDeleteIncomeAndExpenses()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        var salary = await CrudTestHelper.CreateCategoryAsync(client, "Salary");
        var food = await CrudTestHelper.CreateCategoryAsync(client);
        var request = Request(salary.Id);
        request.Type = "Income";
        request.Amount = 1200m;
        var create = await client.PostAsJsonAsync("/api/transactions", request);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var transaction = (await create.Content.ReadFromJsonAsync<TransactionDto>())!;
        var path = $"/api/transactions/{transaction.Id}";
        Assert.Equal(path, create.Headers.Location?.AbsolutePath);
        Assert.Equal("Income", transaction.Type);
        Assert.Equal("Salary", transaction.CategoryName);
        Assert.Equal(1200m, (await client.GetFromJsonAsync<TransactionDto>(path))?.Amount);
        Assert.Single((await client.GetFromJsonAsync<PageResult<TransactionDto>>("/api/transactions"))!.Items);

        var update = await client.PutAsJsonAsync(path, Request(food.Id));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var changed = (await update.Content.ReadFromJsonAsync<TransactionDto>())!;
        Assert.Equal(food.Id, changed.CategoryId);
        Assert.Equal("Food", changed.CategoryName);
        Assert.Equal("Expense", changed.Type);
        Assert.Equal(12.50m, changed.Amount);
        Assert.Equal("Groceries", changed.Description);
        Assert.Equal(changed, await client.GetFromJsonAsync<TransactionDto>(path));
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/categories/{salary.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync($"/api/categories/{food.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync(path, Request(food.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync(path)).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<PageResult<TransactionDto>>("/api/transactions"))!.Items);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/categories/{food.Id}")).StatusCode);
    }

    [PostgreSqlFact]
    public async Task UsersCannotReadOrChangeAnotherUsersTransactionsOrUseTheirCategory()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var owner = await CrudTestHelper.CreateClientAsync(factory);
        using var other = await CrudTestHelper.CreateClientAsync(factory);
        var category = await CrudTestHelper.CreateCategoryAsync(owner);
        var otherCategory = await CrudTestHelper.CreateCategoryAsync(other);
        var created = await owner.PostAsJsonAsync("/api/transactions", Request(category.Id));
        var transaction = (await created.Content.ReadFromJsonAsync<TransactionDto>())!;
        var path = $"/api/transactions/{transaction.Id}";
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync(path, Request(otherCategory.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync(path)).StatusCode);
        Assert.Empty((await other.GetFromJsonAsync<PageResult<TransactionDto>>("/api/transactions"))!.Items);
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsJsonAsync("/api/transactions", Request(category.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync(path, Request(otherCategory.Id))).StatusCode);
        Assert.Equal(category.Id, (await owner.GetFromJsonAsync<TransactionDto>(path))?.CategoryId);
    }

    [PostgreSqlFact]
    public async Task InvalidTransactionValuesAreRejectedWithoutSavingChanges()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        var category = await CrudTestHelper.CreateCategoryAsync(client);
        var create = await client.PostAsJsonAsync("/api/transactions", Request(category.Id));
        var original = (await create.Content.ReadFromJsonAsync<TransactionDto>())!;
        var invalid = new (string Field, object? Value)[]
        {
            ("amount", 0m), ("amount", -1m), ("amount", 12.345m), ("amount", 10000000000000000m),
            ("categoryId", Guid.Empty), ("type", "Transfer"), ("date", "2026-02-30"), ("date", "0001-01-01"),
            ("description", " "), ("description", new string('a', 501))
        };
        foreach (var (field, value) in invalid)
        {
            var payload = new Dictionary<string, object?>
            {
                ["categoryId"] = category.Id, ["amount"] = 12.50m, ["type"] = "Expense", ["date"] = "2026-11-30", ["description"] = "Groceries"
            };
            payload[field] = value;
            var post = await client.PostAsJsonAsync("/api/transactions", payload);
            Assert.Equal(HttpStatusCode.BadRequest, post.StatusCode);
            Assert.Equal("application/problem+json", post.Content.Headers.ContentType?.MediaType);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/transactions/{original.Id}", payload)).StatusCode);
        }
        Assert.Equal(original, await client.GetFromJsonAsync<TransactionDto>($"/api/transactions/{original.Id}"));
        Assert.Single((await client.GetFromJsonAsync<PageResult<TransactionDto>>("/api/transactions"))!.Items);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/transactions", Request(Guid.NewGuid()))).StatusCode);
    }

    [PostgreSqlFact]
    public async Task RequestBodyCannotOverrideTheOwner()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var owner = await CrudTestHelper.CreateClientAsync(factory);
        using var other = await CrudTestHelper.CreateClientAsync(factory);
        var otherAccount = (await other.GetFromJsonAsync<UserDto>("/api/auth/me"))!;
        var category = await CrudTestHelper.CreateCategoryAsync(owner);
        var response = await owner.PostAsJsonAsync("/api/transactions", new
        {
            userId = otherAccount.Id, categoryId = category.Id, amount = 10m, type = "Expense", date = "2026-11-30", description = "Test"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Single((await owner.GetFromJsonAsync<PageResult<TransactionDto>>("/api/transactions"))!.Items);
        Assert.Empty((await other.GetFromJsonAsync<PageResult<TransactionDto>>("/api/transactions"))!.Items);
    }

    [PostgreSqlFact]
    public async Task AnonymousAndServiceAccountsCannotUseCategoryOrTransactionCrud()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var anonymous = factory.CreateClient();
        using var service = await CrudTestHelper.CreateClientAsync(factory, UserRole.Service);
        foreach (var resource in new[] { "categories", "transactions" })
        {
            var collection = $"/api/{resource}";
            var item = $"{collection}/{Guid.NewGuid()}";
            var endpoints = new[] { (HttpMethod.Get, collection), (HttpMethod.Get, item), (HttpMethod.Post, collection), (HttpMethod.Put, item), (HttpMethod.Delete, item) };
            foreach (var (method, path) in endpoints)
            {
                using var unauthenticated = new HttpRequestMessage(method, path);
                using var forbidden = new HttpRequestMessage(method, path);
                if (method == HttpMethod.Post || method == HttpMethod.Put)
                {
                    unauthenticated.Content = JsonContent.Create(new { });
                    forbidden.Content = JsonContent.Create(new { });
                }
                Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.SendAsync(unauthenticated)).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await service.SendAsync(forbidden)).StatusCode);
            }
        }
    }

    private static TransactionRequest Request(Guid categoryId) => new()
    {
        CategoryId = categoryId, Amount = 12.50m, Type = "Expense", Date = new DateOnly(2026, 11, 30), Description = " Groceries "
    };
}
