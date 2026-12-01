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
public class BudgetApiTests(PostgreSqlFixture fixture) : IClassFixture<PostgreSqlFixture>
{
    [PostgreSqlFact]
    public async Task SummaryUsesOnlyOwnTransactionsWithinTheRequestedMonth()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var owner = await CrudTestHelper.CreateClientAsync(factory);
        using var other = await CrudTestHelper.CreateClientAsync(factory);
        await AddAsync(owner, "2026-12-01", 1000, "Income");
        await AddAsync(owner, "2026-12-31", 120.25m, "Expense");
        await AddAsync(owner, "2026-12-10", 30.50m, "Expense");
        await AddAsync(owner, "2026-11-30", 999, "Expense");
        await AddAsync(owner, "2027-01-01", 999, "Income");
        await AddAsync(other, "2026-12-10", 999, "Expense");
        (await owner.PutAsJsonAsync("/api/budgets/2026-12", new { amount = 200 })).EnsureSuccessStatusCode();
        (await other.PutAsJsonAsync("/api/budgets/2026-12", new { amount = 999 })).EnsureSuccessStatusCode();
        var summary = (await owner.GetFromJsonAsync<MonthlySummaryDto>("/api/budgets/2026-12/summary"))!;
        Assert.Equal(new MonthlySummaryDto("2026-12", 1000, 150.75m, 849.25m, 200, 49.25m, false), summary);
    }

    [PostgreSqlFact]
    public async Task BudgetCanBeReplacedAndOverspendingDoesNotDependOnIncome()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        await AddAsync(client, "2026-12-01", 1000, "Income");
        await AddAsync(client, "2026-12-02", 50, "Expense");
        foreach (var amount in new[] { 100m, 50m, 25m, 0m })
        {
            var response = await client.PutAsJsonAsync("/api/budgets/2026-12", new { amount });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(new MonthlyBudgetDto("2026-12", amount), await response.Content.ReadFromJsonAsync<MonthlyBudgetDto>());
            var summary = (await client.GetFromJsonAsync<MonthlySummaryDto>("/api/budgets/2026-12/summary"))!;
            Assert.Equal(amount - 50, summary.RemainingBudget);
            Assert.Equal(amount < 50, summary.IsOverBudget);
            Assert.Equal(950, summary.Balance);
        }
        var user = (await client.GetFromJsonAsync<UserDto>("/api/auth/me"))!;
        await using var context = fixture.CreateContext();
        Assert.Equal(1, await context.MonthlyBudgets.CountAsync(x => x.UserId == user.Id));
    }

    [PostgreSqlFact]
    public async Task EmptyMonthsAndMissingBudgetsHaveExplicitValues()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        foreach (var month in new[] { "2026-02", "9999-12" })
        {
            Assert.Equal(new MonthlySummaryDto(month, 0, 0, 0, null, null, false),
                await client.GetFromJsonAsync<MonthlySummaryDto>($"/api/budgets/{month}/summary"));
        }
        await AddAsync(client, "2026-02-28", 10, "Expense");
        var noBudget = (await client.GetFromJsonAsync<MonthlySummaryDto>("/api/budgets/2026-02/summary"))!;
        Assert.Null(noBudget.RemainingBudget);
        Assert.False(noBudget.IsOverBudget);
        (await client.PutAsJsonAsync("/api/budgets/2026-03", new { amount = 100 })).EnsureSuccessStatusCode();
        Assert.Equal(new MonthlySummaryDto("2026-03", 0, 0, 0, 100, 100, false),
            await client.GetFromJsonAsync<MonthlySummaryDto>("/api/budgets/2026-03/summary"));
    }

    [PostgreSqlFact]
    public async Task ConcurrentBudgetRequestsLeaveOneBudgetPerMonth()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        var responses = await Task.WhenAll(
            client.PutAsJsonAsync("/api/budgets/2026-12", new { amount = 100 }),
            client.PutAsJsonAsync("/api/budgets/2026-12", new { amount = 200 }));
        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        var user = (await client.GetFromJsonAsync<UserDto>("/api/auth/me"))!;
        await using var context = fixture.CreateContext();
        var budget = Assert.Single(await context.MonthlyBudgets.Where(x => x.UserId == user.Id).ToListAsync());
        Assert.Contains(budget.Amount, new[] { 100m, 200m });
    }

    [PostgreSqlFact]
    public async Task InvalidMonthsAndAmountsReturnValidationProblems()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        foreach (var month in new[] { "2026-13", "2026-00", "2026-1", "0000-01", "2026-12-01", "hello" })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/api/budgets/{month}/summary")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/budgets/{month}", new { amount = 10 })).StatusCode);
        }
        foreach (var body in new object[] { new { amount = -1 }, new { amount = 1.001m }, new { }, new { amount = (decimal?)null }, new { amount = "bad" } })
        {
            var response = await client.PutAsJsonAsync("/api/budgets/2026-12", body);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        }
    }

    [PostgreSqlFact]
    public async Task BudgetsRequireUserOrAdminAuthentication()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var anonymous = factory.CreateClient();
        using var worker = await CrudTestHelper.CreateClientAsync(factory, UserRole.Service);
        using var admin = await CrudTestHelper.CreateClientAsync(factory, UserRole.Admin);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/budgets/2026-12/summary")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsJsonAsync("/api/budgets/2026-12", new { amount = 10 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await worker.GetAsync("/api/budgets/2026-12/summary")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await worker.PutAsJsonAsync("/api/budgets/2026-12", new { amount = 10 })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync("/api/budgets/2026-12", new { amount = 10 })).StatusCode);
    }

    private static async Task AddAsync(HttpClient client, string date, decimal amount, string type)
    {
        var category = await CrudTestHelper.CreateCategoryAsync(client, Guid.NewGuid().ToString("N"));
        var response = await client.PostAsJsonAsync("/api/transactions", new { categoryId = category.Id, date, amount, type, description = "Test transaction" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }
}

public class BudgetServiceTests
{
    [Theory]
    [InlineData(null, 10, null, false)]
    [InlineData(50, 10, 40, false)]
    [InlineData(50, 50, 0, false)]
    [InlineData(50, 60, -10, true)]
    [InlineData(0, 10, -10, true)]
    public async Task SummaryCalculatesBalanceAndRemainingBudget(int? amount, int expenses, int? remaining, bool overBudget)
    {
        var user = Guid.NewGuid();
        var month = new DateOnly(2026, 12, 1);
        var budgets = new Mock<IBudgetRepository>(MockBehavior.Strict);
        var transactions = new Mock<ITransactionRepository>(MockBehavior.Strict);
        budgets.Setup(x => x.GetForMonthAsync(user, month, default)).ReturnsAsync(amount is null ? null : new MonthlyBudget { Amount = amount.Value });
        transactions.Setup(x => x.GetTotalsForMonthAsync(user, month, default)).ReturnsAsync(new TransactionTotals(100, expenses));
        var summary = await new BudgetService(budgets.Object, transactions.Object).GetSummaryAsync(user, "2026-12");
        Assert.Equal(100 - expenses, summary.Balance);
        Assert.Equal((decimal?)remaining, summary.RemainingBudget);
        Assert.Equal(overBudget, summary.IsOverBudget);
        budgets.VerifyAll();
        transactions.VerifyAll();
    }

    [Fact]
    public async Task ServiceValidatesBeforeSaving()
    {
        var budgets = new Mock<IBudgetRepository>(MockBehavior.Strict);
        var transactions = new Mock<ITransactionRepository>(MockBehavior.Strict);
        var service = new BudgetService(budgets.Object, transactions.Object);
        await Assert.ThrowsAsync<RequestValidationException>(() => service.SetAsync(Guid.NewGuid(), "2026-12", new BudgetRequest { Amount = -1 }));
        await Assert.ThrowsAsync<RequestValidationException>(() => service.SetAsync(Guid.NewGuid(), "2026-12", new BudgetRequest()));
        await Assert.ThrowsAsync<RequestValidationException>(() => service.GetSummaryAsync(Guid.NewGuid(), "invalid"));
        budgets.VerifyNoOtherCalls();
        transactions.VerifyNoOtherCalls();
    }
}
