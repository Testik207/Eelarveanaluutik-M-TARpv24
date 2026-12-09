using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Repositories;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Eelarveanaluutik.Api.Data;

public class LocalSetupService(BudgetDbContext database, IUserRepository users, IAuthService authentication,
    IHostEnvironment environment, IConfiguration configuration)
{
    public async Task PrepareAsync(CancellationToken cancellationToken = default)
    {
        if (!environment.IsDevelopment())
            throw new InvalidOperationException("Local setup is available only in Development.");

        var account = new RegisterRequest
        {
            Email = configuration["LocalWorker:Email"] ?? string.Empty,
            Password = configuration["LocalWorker:Password"] ?? string.Empty,
            DisplayName = "Local Worker"
        };
        if (string.IsNullOrWhiteSpace(account.Email) || account.Password.Length < 32)
            throw new InvalidOperationException("Local setup requires a generated Worker email and password.");

        await database.Database.MigrateAsync(cancellationToken);
        var existing = await users.FindByNormalizedEmailAsync(account.Email.Trim().ToUpperInvariant(), cancellationToken);
        if (existing is null)
            await authentication.CreateAccountAsync(account, UserRole.Service, cancellationToken);
        else
        {
            if (existing.Role != UserRole.Service)
                throw new InvalidOperationException("The configured local Worker email belongs to another account role.");
            // Repeated starts verify the saved credentials without changing existing accounts.
            await authentication.LoginAsync(new LoginRequest { Email = account.Email, Password = account.Password }, cancellationToken);
        }
    }
}
