using System.Net;
using System.Net.Http.Json;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Eelarveanaluutik.Tests;

[Trait("Category", "PostgreSQL")]
public class AnalyticsApiTests(PostgreSqlFixture fixture) : IClassFixture<PostgreSqlFixture>
{
    [PostgreSqlFact]
    public async Task AggregatesOnlyOwnExpensesAndFillsMissingMonthsAcrossYearBoundary()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var owner = await CrudTestHelper.CreateClientAsync(factory);
        using var other = await CrudTestHelper.CreateClientAsync(factory);
        var food = await CrudTestHelper.CreateCategoryAsync(owner, "Toit");
        var travel = await CrudTestHelper.CreateCategoryAsync(owner, "Transport");
        var otherFood = await CrudTestHelper.CreateCategoryAsync(other, "Toit");
        await AddAsync(owner, food.Id, new DateOnly(2024, 12, 1), 10);
        await AddAsync(owner, food.Id, new DateOnly(2024, 12, 31), 20.25m);
        await AddAsync(owner, travel.Id, new DateOnly(2024, 12, 31), 5);
        await AddAsync(owner, food.Id, new DateOnly(2024, 12, 10), 1000, TransactionType.Income);
        await AddAsync(owner, food.Id, new DateOnly(2024, 7, 1), 7);
        await AddAsync(owner, food.Id, new DateOnly(2024, 6, 30), 999);
        await AddAsync(owner, food.Id, new DateOnly(2025, 1, 1), 50);
        await AddAsync(owner, food.Id, new DateOnly(2025, 2, 1), 999);
        await AddAsync(other, otherFood.Id, new DateOnly(2024, 12, 15), 999);
        var result = (await owner.GetFromJsonAsync<SpendingAnalyticsDto>("/api/analytics/spending?month=2025-01"))!;
        Assert.Equal(50, result.TotalExpenses);
        Assert.Equal(food.Id, Assert.Single(result.Categories).CategoryId);
        Assert.Equal(new[] { "2024-08", "2024-09", "2024-10", "2024-11", "2024-12", "2025-01" }, result.Months.Select(x => x.Month));
        Assert.Equal(new[] { 0m, 0m, 0m, 0m, 35.25m, 50m }, result.Months.Select(x => x.Expenses));
        var december = (await owner.GetFromJsonAsync<SpendingAnalyticsDto>("/api/analytics/spending?month=2024-12"))!;
        Assert.Equal(35.25m, december.TotalExpenses);
        Assert.Equal(new[] { food.Id, travel.Id }, december.Categories.Select(x => x.CategoryId));
        Assert.Equal(new[] { 30.25m, 5m }, december.Categories.Select(x => x.Expenses));
    }

    [PostgreSqlFact]
    public async Task EmptyAndIncomeOnlyMonthsHaveNoExpenseCategoriesAndZeroSeries()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        var food = await CrudTestHelper.CreateCategoryAsync(client);
        await AddAsync(client, food.Id, new DateOnly(2024, 2, 29), 100, TransactionType.Income);
        var result = (await client.GetFromJsonAsync<SpendingAnalyticsDto>("/api/analytics/spending?month=2024-02"))!;
        Assert.Empty(result.Categories);
        Assert.Equal(0, result.TotalExpenses);
        Assert.Equal(6, result.Months.Count);
        Assert.All(result.Months, month => Assert.Equal(0, month.Expenses));
        var firstMonth = (await client.GetFromJsonAsync<SpendingAnalyticsDto>("/api/analytics/spending?month=0001-01"))!;
        Assert.Equal("0001-01", Assert.Single(firstMonth.Months).Month);
    }

    [PostgreSqlFact]
    public async Task RequiresUserOrAdminAndValidMonth()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        using var worker = await CrudTestHelper.CreateClientAsync(factory, UserRole.Service);
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/analytics/spending?month=2024-02")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await worker.GetAsync("/api/analytics/spending?month=2024-02")).StatusCode);
        foreach (var month in new[] { "", "bad", "2024-13", "0000-01", "2024-2" })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/analytics/spending?month=" + month)).StatusCode);
    }

    private async Task AddAsync(HttpClient client, Guid category, DateOnly date, decimal amount, TransactionType type = TransactionType.Expense)
    {
        var user = (await client.GetFromJsonAsync<UserDto>("/api/auth/me"))!;
        await using var context = fixture.CreateContext();
        context.Transactions.Add(new Transaction { UserId = user.Id, CategoryId = category, Date = date, Amount = amount, Type = type, Description = "Analytics test" });
        await context.SaveChangesAsync();
    }
}
