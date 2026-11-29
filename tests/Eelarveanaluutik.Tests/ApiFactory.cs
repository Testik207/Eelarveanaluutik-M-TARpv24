using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Eelarveanaluutik.Tests;

public class ApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:BudgetDatabase"] = connectionString,
            ["Jwt:SigningKey"] = JwtTokenTests.TestKey,
            ["Jwt:Issuer"] = "Eelarveanaluutik.Api",
            ["Jwt:Audience"] = "Eelarveanaluutik.Clients",
            ["SeedDemoData"] = "false",
            ["Logging:LogLevel:Default"] = "Error"
        }));
    }
}
