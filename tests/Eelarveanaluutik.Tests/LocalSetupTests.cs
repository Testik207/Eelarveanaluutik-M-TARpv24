using Eelarveanaluutik.Api.Data;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Repositories;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace Eelarveanaluutik.Tests;

public class LocalSetupTests(PostgreSqlFixture fixture) : IClassFixture<PostgreSqlFixture>
{
    private const string Email = "local-worker@example.invalid";
    private const string Password = "LocalWorkerPasswordWithMoreThan32Characters!";

    [PostgreSqlFact]
    public async Task RepeatedSetupPreservesUserDataAndCreatesOnlyOneServiceAccount()
    {
        await using var api = new ApiFactory(fixture.ConnectionString);
        using var scope = api.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<BudgetDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var authentication = scope.ServiceProvider.GetRequiredService<IAuthService>();
        var user = await authentication.RegisterAsync(new RegisterRequest { Email = "owner@example.invalid", DisplayName = "Mari", Password = "OwnerPassword123!" });
        context.Categories.Add(new Category { UserId = user.User.Id, Name = "Toit", NormalizedName = "TOIT" });
        await context.SaveChangesAsync();
        var setup = new LocalSetupService(context, users, authentication, Environment("Development"), Configuration());

        await setup.PrepareAsync();
        await setup.PrepareAsync();

        Assert.Equal(1, await context.Users.CountAsync(x => x.NormalizedEmail == Email.ToUpperInvariant()));
        Assert.Equal(UserRole.Service, (await users.FindByNormalizedEmailAsync(Email.ToUpperInvariant()))!.Role);
        Assert.Equal(1, await context.Categories.CountAsync(x => x.UserId == user.User.Id));
        Assert.Equal("Service", (await authentication.LoginAsync(new LoginRequest { Email = Email, Password = Password })).User.Role);
    }

    [PostgreSqlFact]
    public async Task SetupDoesNotPromoteAnExistingUserOrResetItsPassword()
    {
        await using var api = new ApiFactory(fixture.ConnectionString);
        using var scope = api.Services.CreateScope();
        var authentication = scope.ServiceProvider.GetRequiredService<IAuthService>();
        await authentication.RegisterAsync(new RegisterRequest { Email = "existing-" + Email, DisplayName = "Owner", Password = "OriginalPassword123!" });
        var setup = new LocalSetupService(scope.ServiceProvider.GetRequiredService<BudgetDbContext>(),
            scope.ServiceProvider.GetRequiredService<IUserRepository>(), authentication, Environment("Development"), Configuration(email: "existing-" + Email));

        await Assert.ThrowsAsync<InvalidOperationException>(() => setup.PrepareAsync());
        Assert.Equal("User", (await authentication.LoginAsync(new LoginRequest { Email = "existing-" + Email, Password = "OriginalPassword123!" })).User.Role);
    }

    [Theory]
    [InlineData("Production", true)]
    [InlineData("Staging", true)]
    [InlineData("Development", false)]
    public async Task InvalidEnvironmentOrCredentialsFailBeforeDatabaseAccess(string environment, bool credentials)
    {
        await using var context = new BudgetDbContext(new DbContextOptionsBuilder<BudgetDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=unused;Username=unused").Options);
        var users = new Mock<IUserRepository>(MockBehavior.Strict);
        var authentication = new Mock<IAuthService>(MockBehavior.Strict);
        var setup = new LocalSetupService(context, users.Object, authentication.Object, Environment(environment), Configuration(credentials));
        await Assert.ThrowsAsync<InvalidOperationException>(() => setup.PrepareAsync());
        users.VerifyNoOtherCalls(); authentication.VerifyNoOtherCalls();
    }

    private static IHostEnvironment Environment(string name)
    {
        var environment = new Mock<IHostEnvironment>(); environment.SetupGet(x => x.EnvironmentName).Returns(name); return environment.Object;
    }

    private static IConfiguration Configuration(bool credentials = true, string email = Email) => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["LocalWorker:Email"] = credentials ? email : null,
        ["LocalWorker:Password"] = credentials ? Password : null
    }).Build();
}
