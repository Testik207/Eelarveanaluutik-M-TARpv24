using System.Net;
using System.Net.Http.Json;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Contracts;

namespace Eelarveanaluutik.Tests;

[Trait("Category", "PostgreSQL")]
public class CategoryApiTests(PostgreSqlFixture fixture) : IClassFixture<PostgreSqlFixture>
{
    [PostgreSqlFact]
    public async Task UserCanCreateReadRenameAndDeleteACategory()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        var create = await client.PostAsJsonAsync("/api/categories", new CategoryRequest { Name = " Food " });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var category = (await create.Content.ReadFromJsonAsync<CategoryDto>())!;
        Assert.Equal($"/api/categories/{category.Id}", create.Headers.Location?.AbsolutePath);
        Assert.Equal("Food", (await client.GetFromJsonAsync<CategoryDto>(create.Headers.Location))?.Name);
        Assert.Single((await client.GetFromJsonAsync<List<CategoryDto>>("/api/categories"))!);
        var update = await client.PutAsJsonAsync($"/api/categories/{category.Id}", new CategoryRequest { Name = "Groceries" });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal("Groceries", (await update.Content.ReadFromJsonAsync<CategoryDto>())?.Name);
        Assert.Equal("Groceries", (await client.GetFromJsonAsync<CategoryDto>($"/api/categories/{category.Id}"))?.Name);
        var delete = await client.DeleteAsync($"/api/categories/{category.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Empty(await delete.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/categories/{category.Id}")).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<List<CategoryDto>>("/api/categories"))!);
    }

    [PostgreSqlFact]
    public async Task CategoryNamesAreUniquePerOwnerAndAllowCaseOnlyRenames()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        var food = await CrudTestHelper.CreateCategoryAsync(client);
        var transport = await CrudTestHelper.CreateCategoryAsync(client, "Transport");
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/categories", new CategoryRequest { Name = " food " })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"/api/categories/{transport.Id}", new CategoryRequest { Name = "FOOD" })).StatusCode);
        Assert.Equal("Transport", (await client.GetFromJsonAsync<CategoryDto>($"/api/categories/{transport.Id}"))?.Name);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/categories/{food.Id}", new CategoryRequest { Name = "FOOD" })).StatusCode);
        using var other = await CrudTestHelper.CreateClientAsync(factory);
        await CrudTestHelper.CreateCategoryAsync(other);
    }

    [PostgreSqlFact]
    public async Task EvenAnAdminCannotReadChangeOrDeleteAnotherUsersCategory()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var owner = await CrudTestHelper.CreateClientAsync(factory);
        using var other = await CrudTestHelper.CreateClientAsync(factory, UserRole.Admin);
        var category = await CrudTestHelper.CreateCategoryAsync(owner);
        var path = $"/api/categories/{category.Id}";
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync(path, new CategoryRequest { Name = "Changed" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync(path)).StatusCode);
        Assert.Empty((await other.GetFromJsonAsync<List<CategoryDto>>("/api/categories"))!);
        Assert.Equal("Food", (await owner.GetFromJsonAsync<CategoryDto>(path))?.Name);
    }

    [PostgreSqlFact]
    public async Task InvalidCategoryNamesReturnBadRequest()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        var category = await CrudTestHelper.CreateCategoryAsync(client);
        foreach (var name in new[] { "", "   ", new string('a', 81) })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/categories", new CategoryRequest { Name = name })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/categories/{category.Id}", new CategoryRequest { Name = name })).StatusCode);
        }
        Assert.Equal("Food", (await client.GetFromJsonAsync<CategoryDto>($"/api/categories/{category.Id}"))?.Name);
    }

    [PostgreSqlFact]
    public async Task CategoryUsedByARuleCannotBeDeleted()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        var category = await CrudTestHelper.CreateCategoryAsync(client);
        var user = (await client.GetFromJsonAsync<UserDto>("/api/auth/me"))!;
        await using var context = fixture.CreateContext();
        context.CategoryRules.Add(new CategoryRule { UserId = user.Id, CategoryId = category.Id, Keyword = "Rimi" });
        await context.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync($"/api/categories/{category.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/categories/{category.Id}")).StatusCode);
    }
}
