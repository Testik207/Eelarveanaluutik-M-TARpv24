using System.Net;
using System.Net.Http.Json;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Repositories;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Moq;

namespace Eelarveanaluutik.Tests;

[Trait("Category", "PostgreSQL")]
public class CategoryRuleApiTests(PostgreSqlFixture fixture) : IClassFixture<PostgreSqlFixture>
{
    [PostgreSqlFact]
    public async Task OwnerCanCreateReadUpdateAndDeleteRules()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        var food = await CrudTestHelper.CreateCategoryAsync(client);
        var transport = await CrudTestHelper.CreateCategoryAsync(client, "Transport");
        var created = await client.PostAsJsonAsync("/api/category-rules", new { keyword = " Rimi ", categoryId = food.Id, priority = 10 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var rule = (await created.Content.ReadFromJsonAsync<CategoryRuleDto>())!;
        Assert.Equal("Rimi", rule.Keyword);
        Assert.Equal(food.Name, rule.CategoryName);
        Assert.Equal(rule, await client.GetFromJsonAsync<CategoryRuleDto>(created.Headers.Location));
        Assert.Equal(rule, Assert.Single((await client.GetFromJsonAsync<List<CategoryRuleDto>>("/api/category-rules"))!));
        var updated = await client.PutAsJsonAsync($"/api/category-rules/{rule.Id}", new { keyword = "Bus", categoryId = transport.Id, priority = 20 });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(new CategoryRuleDto(rule.Id, "Bus", transport.Id, transport.Name, 20), await updated.Content.ReadFromJsonAsync<CategoryRuleDto>());
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/category-rules/{rule.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/category-rules/{rule.Id}")).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<List<CategoryRuleDto>>("/api/category-rules"))!);
    }

    [PostgreSqlFact]
    public async Task ForeignRulesAndCategoriesAreNotAccessible()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var owner = await CrudTestHelper.CreateClientAsync(factory);
        using var other = await CrudTestHelper.CreateClientAsync(factory);
        var category = await CrudTestHelper.CreateCategoryAsync(owner);
        var rule = await CreateAsync(owner, category.Id, "Rimi", 100);
        var ownCategory = await CrudTestHelper.CreateCategoryAsync(other);
        var body = new { keyword = "Rimi", categoryId = ownCategory.Id, priority = 1 };
        Assert.Empty((await other.GetFromJsonAsync<List<CategoryRuleDto>>("/api/category-rules"))!);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/category-rules/{rule.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"/api/category-rules/{rule.Id}", body)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/category-rules/{rule.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await other.PostAsJsonAsync("/api/category-rules/match", new { description = "Rimi shop" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsJsonAsync("/api/category-rules", new { keyword = "Rimi", categoryId = category.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.DeleteAsync($"/api/categories/{category.Id}")).StatusCode);
    }

    [PostgreSqlFact]
    public async Task MatchIsCaseInsensitiveAndPrefersPriorityThenKeywordLength()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        var food = await CrudTestHelper.CreateCategoryAsync(client);
        var home = await CrudTestHelper.CreateCategoryAsync(client, "Home");
        await CreateAsync(client, home.Id, "Rimi", 1);
        var specific = await CreateAsync(client, food.Id, "Rimi shop", 1);
        var match = await client.PostAsJsonAsync("/api/category-rules/match", new { description = "Payment at RIMI SHOP Tallinn" });
        Assert.Equal(new RuleMatchDto(specific.Id, food.Id, food.Name), await match.Content.ReadFromJsonAsync<RuleMatchDto>());
        var priority = await CreateAsync(client, home.Id, "Rimi", 2);
        match = await client.PostAsJsonAsync("/api/category-rules/match", new { description = "rimi shop" });
        Assert.Equal(priority.Id, (await match.Content.ReadFromJsonAsync<RuleMatchDto>())!.RuleId);
        var list = (await client.GetFromJsonAsync<List<CategoryRuleDto>>("/api/category-rules"))!;
        Assert.Equal(priority.Id, list[0].Id);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/category-rules/match", new { description = "No matching description" })).StatusCode);
    }

    [PostgreSqlFact]
    public async Task InvalidRulesAndDescriptionsReturnValidationProblems()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        var category = await CrudTestHelper.CreateCategoryAsync(client);
        foreach (var body in new object[]
        {
            new { keyword = " ", categoryId = category.Id }, new { keyword = new string('a', 121), categoryId = category.Id },
            new { keyword = "Rimi", categoryId = Guid.Empty }, new { keyword = "Rimi", categoryId = Guid.NewGuid() },
            new { keyword = "Rimi", categoryId = category.Id, priority = -1 }, new { keyword = "Rimi", categoryId = category.Id, priority = 1001 }
        })
        {
            var response = await client.PostAsJsonAsync("/api/category-rules", body);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        }
        foreach (var description in new[] { "", " ", new string('a', 501) })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/category-rules/match", new { description })).StatusCode);
    }

    [PostgreSqlFact]
    public async Task RulesRequireUserOrAdminRole()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var anonymous = factory.CreateClient();
        using var worker = await CrudTestHelper.CreateClientAsync(factory, UserRole.Service);
        using var admin = await CrudTestHelper.CreateClientAsync(factory, UserRole.Admin);
        var category = await CrudTestHelper.CreateCategoryAsync(admin);
        foreach (var (client, status) in new[] { (anonymous, HttpStatusCode.Unauthorized), (worker, HttpStatusCode.Forbidden) })
        {
            Assert.Equal(status, (await client.GetAsync("/api/category-rules")).StatusCode);
            Assert.Equal(status, (await client.PostAsJsonAsync("/api/category-rules", new { keyword = "Rimi", categoryId = category.Id })).StatusCode);
            Assert.Equal(status, (await client.PostAsJsonAsync("/api/category-rules/match", new { description = "Rimi" })).StatusCode);
            Assert.Equal(status, (await client.PutAsJsonAsync($"/api/category-rules/{Guid.NewGuid()}", new { keyword = "Rimi", categoryId = category.Id })).StatusCode);
            Assert.Equal(status, (await client.DeleteAsync($"/api/category-rules/{Guid.NewGuid()}")).StatusCode);
        }
        await CreateAsync(admin, category.Id, "Rimi", 1);
    }

    private static async Task<CategoryRuleDto> CreateAsync(HttpClient client, Guid category, string keyword, int priority)
    {
        var response = await client.PostAsJsonAsync("/api/category-rules", new { categoryId = category, keyword, priority });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CategoryRuleDto>())!;
    }
}

public class CategoryRuleMatcherTests
{
    [Theory]
    [InlineData("RIMI Tallinn", true)]
    [InlineData("Payment at rimi", true)]
    [InlineData("Other shop", false)]
    [InlineData("", false)]
    public void MatchesSubstringsWithoutCaseSensitivity(string description, bool expected)
    {
        var rule = new CategoryRule { Keyword = "Rimi" };
        Assert.Equal(expected, CategoryRuleMatcher.Match([rule], description) == rule);
    }

    [Fact]
    public void TiesUseRuleIdAndIgnoreInputOrderAndEmptyKeywords()
    {
        var first = new CategoryRule { Id = Guid.Parse("00000000-0000-0000-0000-000000000001"), Keyword = "Rimi", Priority = 1 };
        var second = new CategoryRule { Id = Guid.Parse("00000000-0000-0000-0000-000000000002"), Keyword = "Rimi", Priority = 1 };
        var empty = new CategoryRule { Keyword = " ", Priority = 1000 };
        Assert.Same(first, CategoryRuleMatcher.Match([second, empty, first], "Rimi"));
        Assert.Same(first, CategoryRuleMatcher.Match([first, second], "Rimi"));
    }

    [Fact]
    public async Task ServiceRejectsInvalidInputBeforeAccessingRepositories()
    {
        var rules = new Mock<ICategoryRuleRepository>(MockBehavior.Strict);
        var categories = new Mock<ICategoryRepository>(MockBehavior.Strict);
        var service = new CategoryRuleService(rules.Object, categories.Object);
        await Assert.ThrowsAsync<RequestValidationException>(() => service.CreateAsync(Guid.NewGuid(), new CategoryRuleRequest { Keyword = " ", CategoryId = Guid.NewGuid() }));
        await Assert.ThrowsAsync<RequestValidationException>(() => service.MatchAsync(Guid.NewGuid(), new RuleMatchRequest()));
        rules.VerifyNoOtherCalls();
        categories.VerifyNoOtherCalls();
    }
}
