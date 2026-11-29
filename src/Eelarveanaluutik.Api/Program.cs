using Eelarveanaluutik.Api.Data;
using Eelarveanaluutik.Api.Errors;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Security;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddPersistence(builder.Configuration, builder.Environment);
builder.Services.AddApplicationServices();
builder.Services.AddAppAuthentication(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();

var app = builder.Build();

if (args.Contains("--check-database"))
{
    using var scope = app.Services.CreateScope();
    var database = scope.ServiceProvider.GetRequiredService<BudgetDbContext>();
    if (!await database.Database.CanConnectAsync())
    {
        throw new InvalidOperationException("Cannot connect to PostgreSQL. Check the local connection configuration.");
    }
    Console.WriteLine("PostgreSQL connection successful.");
    return;
}

if (args.Contains("--create-admin"))
{
    using var scope = app.Services.CreateScope();
    var configuration = builder.Configuration.GetSection("AdminAccount");
    var request = configuration.Get<RegisterRequest>() ?? new RegisterRequest();
    await scope.ServiceProvider.GetRequiredService<IAuthService>().CreateAccountAsync(request, UserRole.Admin);
    Console.WriteLine("Admin account created.");
    return;
}

app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program;
