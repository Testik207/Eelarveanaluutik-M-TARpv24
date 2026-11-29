using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Security;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moq;

namespace Eelarveanaluutik.Tests;

public class ApiErrorTests
{
    private const string UnusedConnection = "Host=127.0.0.1;Database=unused;Username=unused";

    [Fact]
    public async Task InvalidFieldsReturnValidationProblemDetails()
    {
        await using var factory = new ApiFactory(UnusedConnection);
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/register", new { email = "not-an-email", displayName = " ", password = "short" });
        var json = await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.True(json.GetProperty("errors").TryGetProperty("Email", out _));
        Assert.True(json.GetProperty("errors").TryGetProperty("Password", out _));
    }

    [Fact]
    public async Task MalformedJsonReturnsValidationProblemDetails()
    {
        await using var factory = new ApiFactory(UnusedConnection);
        using var client = factory.CreateClient();
        var response = await client.PostAsync("/api/auth/register", new StringContent("{", Encoding.UTF8, "application/json"));
        var json = await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.True(json.TryGetProperty("errors", out _));
    }

    [Fact]
    public async Task MissingTokenAndMissingRouteReturnProblemDetails()
    {
        await using var factory = new ApiFactory(UnusedConnection);
        using var client = factory.CreateClient();
        var unauthorized = await client.GetAsync("/api/auth/me");
        await AssertProblem(unauthorized, HttpStatusCode.Unauthorized);
        Assert.Contains(unauthorized.Headers.WwwAuthenticate, x => x.Scheme == "Bearer");
        await AssertProblem(await client.GetAsync("/api/not-a-route"), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ForbiddenRoleReturnsProblemDetails()
    {
        await using var factory = new ApiFactory(UnusedConnection);
        using var client = factory.CreateClient();
        var token = new JwtTokenIssuer(Options.Create(new JwtOptions { SigningKey = JwtTokenTests.TestKey }), TimeProvider.System)
            .Create(new AppUser { Role = UserRole.Service });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        await AssertProblem(await client.GetAsync("/api/categories"), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task UnexpectedExceptionsDoNotExposeInternalDetails()
    {
        var service = new Mock<IAuthService>();
        service.Setup(x => x.LoginAsync(It.IsAny<LoginRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("private internal connection details"));
        await using var baseFactory = new ApiFactory(UnusedConnection);
        await using var factory = baseFactory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IAuthService>();
            services.AddSingleton(service.Object);
        }));
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = "user@example.com", Password = "example-password" });
        var problem = await AssertProblem(response, HttpStatusCode.InternalServerError);
        Assert.Equal("An unexpected error occurred.", problem.GetProperty("title").GetString());
        Assert.DoesNotContain("private internal", problem.GetRawText());
        Assert.DoesNotContain("stackTrace", problem.GetRawText());
    }

    private static async Task<JsonElement> AssertProblem(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)status, json.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("traceId").GetString()));
        Assert.True(json.TryGetProperty("instance", out _));
        return json;
    }
}
