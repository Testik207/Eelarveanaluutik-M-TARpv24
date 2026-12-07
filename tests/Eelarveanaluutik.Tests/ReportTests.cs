using System.Net;
using System.Net.Http.Json;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Repositories;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Eelarveanaluutik.Worker;
using Microsoft.EntityFrameworkCore;
using Moq;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Eelarveanaluutik.Tests;

[Trait("Category", "PostgreSQL")]
public class ReportApiTests(PostgreSqlFixture fixture) : IClassFixture<PostgreSqlFixture>
{
    [PostgreSqlFact]
    public async Task ReportUsesOwnMonthBoundariesAndPreservesSavedTotalsOnRetries()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var owner = await CrudTestHelper.CreateClientAsync(factory);
        using var other = await CrudTestHelper.CreateClientAsync(factory);
        var food = await CrudTestHelper.CreateCategoryAsync(owner);
        var otherFood = await CrudTestHelper.CreateCategoryAsync(other);
        await AddAsync(owner, food.Id, new DateOnly(2024, 2, 1), 1000, TransactionType.Income);
        await AddAsync(owner, food.Id, new DateOnly(2024, 2, 29), 125.25m, TransactionType.Expense);
        await AddAsync(owner, food.Id, new DateOnly(2024, 1, 31), 999, TransactionType.Expense);
        await AddAsync(owner, food.Id, new DateOnly(2024, 3, 1), 999, TransactionType.Expense);
        await AddAsync(other, otherFood.Id, new DateOnly(2024, 2, 1), 999, TransactionType.Expense);
        var create = await owner.PostAsJsonAsync("/api/reports/monthly", new { month = "2024-02" });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        Assert.Equal(1, (await create.Content.ReadFromJsonAsync<MonthlyReportRunDto>())!.Created);
        var report = (await owner.GetFromJsonAsync<MonthlyReportDto>("/api/reports/monthly/2024-02"))!;
        Assert.Equal(1000, report.Income);
        Assert.Equal(125.25m, report.Expenses);
        Assert.Equal(874.75m, report.Balance);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync("/api/reports/monthly/2024-02")).StatusCode);
        await AddAsync(owner, food.Id, new DateOnly(2024, 2, 2), 50, TransactionType.Expense);
        Assert.Equal(0, (await (await owner.PostAsJsonAsync("/api/reports/monthly", new { month = "2024-02" })).Content.ReadFromJsonAsync<MonthlyReportRunDto>())!.Created);
        Assert.Equal(report, await owner.GetFromJsonAsync<MonthlyReportDto>("/api/reports/monthly/2024-02"));
    }

    [PostgreSqlFact]
    public async Task ConcurrentCreationLeavesOneReportAndEmptyMonthsHaveZeroTotals()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = await CrudTestHelper.CreateClientAsync(factory);
        var responses = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => client.PostAsJsonAsync("/api/reports/monthly", new { month = "2024-02" })));
        var created = 0;
        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            created += (await response.Content.ReadFromJsonAsync<MonthlyReportRunDto>())!.Created;
        }
        Assert.Equal(1, created);
        var report = (await client.GetFromJsonAsync<MonthlyReportDto>("/api/reports/monthly/2024-02"))!;
        Assert.Equal(0, report.Income);
        Assert.Equal(0, report.Expenses);
        var user = (await client.GetFromJsonAsync<UserDto>("/api/auth/me"))!;
        await using var context = fixture.CreateContext();
        Assert.Equal(1, await context.MonthlyReports.CountAsync(x => x.UserId == user.Id));
    }

    [PostgreSqlFact]
    public async Task ServiceCreatesReportsForUserAndAdminAccountsWithoutServiceReports()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var user = await CrudTestHelper.CreateClientAsync(factory);
        using var admin = await CrudTestHelper.CreateClientAsync(factory, UserRole.Admin);
        using var worker = await CrudTestHelper.CreateClientAsync(factory, UserRole.Service);
        var response = await worker.PostAsJsonAsync("/api/reports/monthly", new { month = "2024-01" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await response.Content.ReadFromJsonAsync<MonthlyReportRunDto>())!.Created >= 2);
        Assert.Equal(HttpStatusCode.OK, (await user.GetAsync("/api/reports/monthly/2024-01")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/reports/monthly/2024-01")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await worker.GetAsync("/api/reports/monthly/2024-01")).StatusCode);
        await using var context = fixture.CreateContext();
        Assert.False(await context.MonthlyReports.AnyAsync(x => x.User.Role == UserRole.Service));
    }

    [PostgreSqlFact]
    public async Task RejectsInvalidOpenAndFutureMonthsAndRequiresAuthentication()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var owner = await CrudTestHelper.CreateClientAsync(factory);
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/reports/monthly", new { month = "2024-01" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/reports/monthly/2024-01")).StatusCode);
        foreach (var month in new[] { "", "bad", "2026-13", "2026-1", DateTime.UtcNow.ToString("yyyy-MM"), DateTime.UtcNow.AddMonths(1).ToString("yyyy-MM") })
            Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync("/api/reports/monthly", new { month })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.GetAsync("/api/reports/monthly/bad")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync("/api/reports/monthly/2024-01")).StatusCode);
    }

    [PostgreSqlFact]
    public async Task HostedWorkerRequestsPreviousMonthReportThroughTheRealApiOnTheFirstDay()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var owner = await CrudTestHelper.CreateClientAsync(factory);
        var user = (await owner.GetFromJsonAsync<UserDto>("/api/auth/me"))!;
        var email = Guid.NewGuid().ToString("N") + "@example.com";
        const string password = "worker-test-password";
        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<IAuthService>().CreateAccountAsync(
                new RegisterRequest { Email = email, Password = password, DisplayName = "Worker" }, UserRole.Service);
        var now = DateTimeOffset.UtcNow;
        var firstDay = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var month = new DateOnly(now.Year, now.Month, 1).AddMonths(-1);
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ImportApi:BaseUrl"] = "http://localhost/", ["ImportApi:Email"] = email, ["ImportApi:Password"] = password
        });
        builder.Services.AddImportWorker(builder.Configuration);
        builder.Services.AddSingleton<TimeProvider>(new WorkerReportClock(firstDay));
        builder.Services.AddHttpClient(ImportApiClient.ClientName).ConfigurePrimaryHttpMessageHandler(() => factory.Server.CreateHandler());
        using var host = builder.Build();
        await host.StartAsync();
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await using var context = fixture.CreateContext();
            while (!await context.MonthlyReports.AnyAsync(x => x.UserId == user.Id && x.Month == month, timeout.Token))
                await Task.Delay(25, timeout.Token);
            Assert.Equal(1, await context.MonthlyReports.CountAsync(x => x.UserId == user.Id && x.Month == month));
        }
        finally { await host.StopAsync(); }
    }

    private sealed class WorkerReportClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private async Task AddAsync(HttpClient client, Guid category, DateOnly date, decimal amount, TransactionType type)
    {
        var user = (await client.GetFromJsonAsync<UserDto>("/api/auth/me"))!;
        await using var context = fixture.CreateContext();
        context.Transactions.Add(new Transaction { UserId = user.Id, CategoryId = category, Date = date, Amount = amount, Type = type, Description = "Report test" });
        await context.SaveChangesAsync();
    }
}

public class MonthlyReportSchedulerTests
{
    [Fact]
    public async Task RunsOnTheFirstDayOnlyOnceAndHandlesYearBoundaries()
    {
        var clock = new ReportClock { Now = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero) };
        var api = new Mock<IMonthlyReportApiClient>();
        api.Setup(x => x.CreateMonthlyReportsAsync(It.IsAny<string>(), default)).ReturnsAsync((string month, CancellationToken _) => new MonthlyReportRunDto(month, 1));
        var scheduler = new MonthlyReportScheduler(api.Object, clock);
        await scheduler.RunOnceAsync(default);
        await scheduler.RunOnceAsync(default);
        api.Verify(x => x.CreateMonthlyReportsAsync("2026-12", default), Times.Once());
        clock.Now = clock.Now.AddDays(1);
        await scheduler.RunOnceAsync(default);
        clock.Now = new DateTimeOffset(2027, 2, 1, 0, 0, 0, TimeSpan.Zero);
        await scheduler.RunOnceAsync(default);
        api.Verify(x => x.CreateMonthlyReportsAsync("2027-01", default), Times.Once());
    }

    [Fact]
    public async Task RetriesAfterFailureAndDoesNotRunBeforeTheFirstDay()
    {
        var clock = new ReportClock { Now = new DateTimeOffset(2026, 12, 31, 23, 0, 0, TimeSpan.Zero) };
        var api = new Mock<IMonthlyReportApiClient>(MockBehavior.Strict);
        var scheduler = new MonthlyReportScheduler(api.Object, clock);
        await scheduler.RunOnceAsync(default);
        api.VerifyNoOtherCalls();
        clock.Now = clock.Now.AddHours(1);
        api.SetupSequence(x => x.CreateMonthlyReportsAsync("2026-12", default)).ThrowsAsync(new HttpRequestException("Offline")).ReturnsAsync(new MonthlyReportRunDto("2026-12", 1));
        await Assert.ThrowsAsync<HttpRequestException>(() => scheduler.RunOnceAsync(default));
        await scheduler.RunOnceAsync(default);
        api.Verify(x => x.CreateMonthlyReportsAsync("2026-12", default), Times.Exactly(2));
    }

    [Fact]
    public async Task ServiceValidatesMonthBeforeCallingRepository()
    {
        var repository = new Mock<IReportRepository>(MockBehavior.Strict);
        var clock = new ReportClock { Now = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero) };
        var service = new ReportService(repository.Object, clock);
        await Assert.ThrowsAsync<RequestValidationException>(() => service.CreateAsync("2027-01", Guid.NewGuid()));
        await Assert.ThrowsAsync<RequestValidationException>(() => service.CreateAsync("2026-13", null));
        repository.VerifyNoOtherCalls();
    }

    private class ReportClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
