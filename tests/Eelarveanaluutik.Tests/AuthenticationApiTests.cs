using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Eelarveanaluutik.Tests;

[Trait("Category", "PostgreSQL")]
public class AuthenticationApiTests(PostgreSqlFixture fixture) : IClassFixture<PostgreSqlFixture>
{
    [PostgreSqlFact]
    public async Task RegistrationLoginAndMeUseRealBearerTokens()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var request = Request();
        var response = await client.PostAsJsonAsync("/api/auth/register", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("/api/auth/me", response.Headers.Location?.AbsolutePath);
        var registered = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.Equal("User", registered.User.Role);
        var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = request.Email.ToUpperInvariant(), Password = request.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var authenticated = (await login.Content.ReadFromJsonAsync<AuthResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authenticated.AccessToken);
        var me = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal(registered.User.Id, (await me.Content.ReadFromJsonAsync<UserDto>())?.Id);
        Assert.DoesNotContain("password", (await me.Content.ReadAsStringAsync()).ToLowerInvariant());
    }

    [PostgreSqlFact]
    public async Task DuplicateRegistrationReturnsConflict()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var request = Request();
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/auth/register", request)).StatusCode);
        request.Email = request.Email.ToUpperInvariant();
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/auth/register", request)).StatusCode);
    }

    [PostgreSqlFact]
    public async Task RegistrationCannotAssignAdminRole()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var request = Request();
        var response = await client.PostAsJsonAsync("/api/auth/register", new { request.Email, request.DisplayName, request.Password, role = "Admin" });
        var registered = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.Equal("User", registered.User.Role);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", registered.AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/admin/accounts", new { email = "worker@example.com", displayName = "Worker", password = "worker-password", role = "Service" })).StatusCode);
    }

    [PostgreSqlFact]
    public async Task AdminCanCreateServiceAccountButServiceCannotReadUserCategories()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var admin = Request();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IAuthService>().CreateAccountAsync(admin, UserRole.Admin);
        }
        var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = admin.Email, Password = admin.Password });
        var adminToken = (await login.Content.ReadFromJsonAsync<AuthResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken.AccessToken);
        var service = Request();
        var create = await client.PostAsJsonAsync("/api/admin/accounts", new { service.Email, service.DisplayName, service.Password, role = "Service" });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        Assert.Equal("Service", (await create.Content.ReadFromJsonAsync<UserDto>())?.Role);
        var serviceLogin = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = service.Email, Password = service.Password });
        var serviceToken = (await serviceLogin.Content.ReadFromJsonAsync<AuthResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", serviceToken.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/categories")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/admin/accounts", new { service.Email, service.DisplayName, service.Password, role = "Admin" })).StatusCode);
    }

    [PostgreSqlFact]
    public async Task CategoryEndpointReturnsOnlyTheTokenOwnersRecords()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var first = (await (await client.PostAsJsonAsync("/api/auth/register", Request())).Content.ReadFromJsonAsync<AuthResponse>())!;
        var second = (await (await client.PostAsJsonAsync("/api/auth/register", Request())).Content.ReadFromJsonAsync<AuthResponse>())!;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ICategoryService>().CreateAsync(second.User.Id, "Private category");
        }
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", first.AccessToken);
        Assert.Empty((await client.GetFromJsonAsync<List<CategoryDto>>("/api/categories"))!);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", second.AccessToken);
        Assert.Single((await client.GetFromJsonAsync<List<CategoryDto>>("/api/categories"))!);
    }

    [PostgreSqlFact]
    public async Task ExpiredTamperedAndWrongAudienceTokensAreRejected()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        foreach (var scenario in new[] { "expired", "signature", "audience", "issuer", "unsigned" })
        {
            var key = scenario == "signature" ? "wrong-signing-key-that-has-at-least-32-bytes" : JwtTokenTests.TestKey;
            var expired = scenario == "expired";
            var jwt = new JwtSecurityToken(
                scenario == "issuer" ? "wrong-issuer" : "Eelarveanaluutik.Api",
                scenario == "audience" ? "wrong-audience" : "Eelarveanaluutik.Clients",
                [new Claim("sub", Guid.NewGuid().ToString()), new Claim("role", "Admin")],
                DateTime.UtcNow.AddHours(-1), expired ? DateTime.UtcNow.AddMinutes(-10) : DateTime.UtcNow.AddMinutes(10),
                scenario == "unsigned" ? null : new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256));
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(jwt));
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        }
    }

    private static RegisterRequest Request() => new()
    {
        Email = Guid.NewGuid().ToString("N") + "@example.com", DisplayName = "Test", Password = "correct-password"
    };
}
