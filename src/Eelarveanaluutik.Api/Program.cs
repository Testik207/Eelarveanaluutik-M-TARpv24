using Eelarveanaluutik.Api.Data;
using Eelarveanaluutik.Api.Documentation;
using Eelarveanaluutik.Api.Errors;
using Eelarveanaluutik.Api.Live;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Security;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers().ConfigureApiBehaviorOptions(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var problem = new ValidationProblemDetails(context.ModelState)
        {
            Status = StatusCodes.Status400BadRequest, Instance = context.HttpContext.Request.Path
        };
        problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
        var result = new BadRequestObjectResult(problem);
        result.ContentTypes.Add("application/problem+json");
        return result;
    };
});
builder.Services.AddPersistence(builder.Configuration, builder.Environment);
builder.Services.AddApplicationServices();
builder.Services.AddScoped<LocalSetupService>();
builder.Services.AddAppAuthentication(builder.Configuration);
builder.Services.AddSignalR();
builder.Services.AddScoped<IImportNotifier, ImportNotifier>();
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
    context.ProblemDetails.Instance ??= context.HttpContext.Request.Path;
});
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddApiDocumentation();
builder.Services.AddCors(options => options.AddPolicy("React", policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

if (args.Contains("--prepare-local"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<LocalSetupService>().PrepareAsync();
    Console.WriteLine("Local database and Worker account ready.");
    return;
}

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
app.UseStatusCodePages();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseCors("React");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHub<ImportHub>("/ws/import", options => options.CloseOnAuthenticationExpiration = true);

app.Run();

public partial class Program;
