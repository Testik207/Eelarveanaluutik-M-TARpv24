using System.Net;
using System.Net.Http.Json;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Repositories;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Moq;

namespace Eelarveanaluutik.Tests;

[Trait("Category", "PostgreSQL")]
public class ForecastApiTests(PostgreSqlFixture fixture) : IClassFixture<PostgreSqlFixture>
{
    private static DateOnly CurrentMonth => new(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);

    [PostgreSqlFact]
    public async Task UsesLastThreeClosedMonthsWithoutCurrentFutureIncomeOrForeignExpenses()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var owner = await CrudTestHelper.CreateClientAsync(factory);
        using var other = await CrudTestHelper.CreateClientAsync(factory);
        var food = await CrudTestHelper.CreateCategoryAsync(owner);
        var otherFood = await CrudTestHelper.CreateCategoryAsync(other);
        var current = CurrentMonth;
        await AddAsync(owner, food.Id, current.AddMonths(-4), 9000);
        await AddAsync(owner, food.Id, current.AddMonths(-3), 60);
        await AddAsync(owner, food.Id, current.AddMonths(-2), 90);
        await AddAsync(owner, food.Id, current.AddDays(-1), 150);
        await AddAsync(owner, food.Id, current, 9000);
        await AddAsync(owner, food.Id, current.AddMonths(1), 9000);
        await AddAsync(owner, food.Id, current.AddMonths(-3), 9000, TransactionType.Income);
        await AddAsync(other, otherFood.Id, current.AddMonths(-1), 9000);
        var forecast = (await owner.GetFromJsonAsync<ExpenseForecastDto>("/api/analytics/forecast"))!;
        Assert.Equal(CalendarMonth.Format(current.AddMonths(1)), forecast.Month);
        Assert.Equal(100m, forecast.Amount);
        Assert.True(forecast.HasEnoughHistory);
        Assert.Equal(3, forecast.RequiredMonths);
        Assert.Equal(3, forecast.AvailableMonths);
        Assert.Equal(new[] { 60m, 90m, 150m }, forecast.Basis.Select(x => x.Expenses));
    }

    [PostgreSqlFact]
    public async Task MissingExpenseMonthsCountAsZeroOnceHistoryReachesThreeClosedMonths()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        var category = await CrudTestHelper.CreateCategoryAsync(client);
        await AddAsync(client, category.Id, CurrentMonth.AddMonths(-3), 30);
        await AddAsync(client, category.Id, CurrentMonth.AddMonths(-1), 60);
        var forecast = (await client.GetFromJsonAsync<ExpenseForecastDto>("/api/analytics/forecast"))!;
        Assert.Equal(30m, forecast.Amount);
        Assert.Equal(new[] { 30m, 0m, 60m }, forecast.Basis.Select(x => x.Expenses));
    }

    [PostgreSqlFact]
    public async Task InsufficientHistoryDoesNotReturnAMadeUpPrediction()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        var category = await CrudTestHelper.CreateCategoryAsync(client);
        await AddAsync(client, category.Id, CurrentMonth, 1000);
        for (var months = 0; months < 3; months++)
        {
            var forecast = (await client.GetFromJsonAsync<ExpenseForecastDto>("/api/analytics/forecast"))!;
            Assert.False(forecast.HasEnoughHistory);
            Assert.Null(forecast.Amount);
            Assert.Equal(months, forecast.AvailableMonths);
            if (months < 2) await AddAsync(client, category.Id, CurrentMonth.AddMonths(-months - 1), 10);
        }
    }

    [PostgreSqlFact]
    public async Task IncomeOnlyHistoryCanHaveAGenuineZeroExpenseForecast()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        var category = await CrudTestHelper.CreateCategoryAsync(client);
        await AddAsync(client, category.Id, CurrentMonth.AddMonths(-3), 1000, TransactionType.Income);
        var forecast = (await client.GetFromJsonAsync<ExpenseForecastDto>("/api/analytics/forecast"))!;
        Assert.True(forecast.HasEnoughHistory);
        Assert.Equal(0m, forecast.Amount);
        Assert.All(forecast.Basis, point => Assert.Equal(0, point.Expenses));
    }

    [PostgreSqlFact]
    public async Task ForecastRequiresUserOrAdminAuthentication()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var anonymous = factory.CreateClient();
        using var worker = await CrudTestHelper.CreateClientAsync(factory, UserRole.Service);
        using var admin = await CrudTestHelper.CreateClientAsync(factory, UserRole.Admin);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/analytics/forecast")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await worker.GetAsync("/api/analytics/forecast")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/analytics/forecast")).StatusCode);
    }

    private async Task AddAsync(HttpClient client, Guid category, DateOnly date, decimal amount, TransactionType type = TransactionType.Expense)
    {
        var user = (await client.GetFromJsonAsync<UserDto>("/api/auth/me"))!;
        await using var context = fixture.CreateContext();
        context.Transactions.Add(new Transaction { UserId = user.Id, CategoryId = category, Date = date, Amount = amount, Type = type, Description = "Forecast test" });
        await context.SaveChangesAsync();
    }
}

public class ForecastCalculationTests
{
    [Fact]
    public async Task RoundsToCentsAndHandlesTheNextYear()
    {
        var user = Guid.NewGuid();
        var current = new DateOnly(2026, 12, 1);
        var repository = new Mock<IAnalyticsRepository>(MockBehavior.Strict);
        repository.Setup(x => x.GetFirstTransactionDateAsync(user, current, default)).ReturnsAsync(new DateOnly(2026, 9, 15));
        repository.Setup(x => x.GetMonthsAsync(user, new DateOnly(2026, 9, 1), new DateOnly(2026, 11, 30), default))
            .ReturnsAsync(new[] { new MonthlyExpenseTotal(2026, 9, 100), new MonthlyExpenseTotal(2026, 10, 100), new MonthlyExpenseTotal(2026, 11, 100.02m) });
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 7, 0, 0, 0, TimeSpan.Zero));
        var result = await new AnalyticsService(repository.Object, clock).GetForecastAsync(user);
        Assert.Equal("2027-01", result.Month);
        Assert.Equal(100.01m, result.Amount);
        repository.VerifyAll();
    }

    [Fact]
    public async Task EmptyHistorySkipsMonthlyAggregation()
    {
        var repository = new Mock<IAnalyticsRepository>(MockBehavior.Strict);
        repository.Setup(x => x.GetFirstTransactionDateAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), default)).ReturnsAsync((DateOnly?)null);
        var result = await new AnalyticsService(repository.Object, TimeProvider.System).GetForecastAsync(Guid.NewGuid());
        Assert.Null(result.Amount);
        Assert.Empty(result.Basis);
        repository.Verify(x => x.GetMonthsAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()), Times.Never());
    }

    private class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
