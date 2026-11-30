using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Eelarveanaluutik.Tests;

public class ApiDocumentationTests
{
    private const string UnusedConnection = "Host=127.0.0.1;Database=unused;Username=unused";

    [Fact]
    public async Task SwaggerDescribesBearerAuthenticationAndRequestExamples()
    {
        await using var factory = new ApiFactory(UnusedConnection);
        using var client = factory.CreateClient();
        var document = await client.GetFromJsonAsync<JsonElement>("/swagger/v1/swagger.json");
        var bearer = document.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        Assert.Equal("http", bearer.GetProperty("type").GetString());
        Assert.Equal("bearer", bearer.GetProperty("scheme").GetString());
        Assert.True(document.GetProperty("security")[0].TryGetProperty("Bearer", out _));
        var paths = document.GetProperty("paths");
        var register = paths.GetProperty("/api/auth/register").GetProperty("post");
        Assert.Equal(0, register.GetProperty("security").GetArrayLength());
        Assert.False(string.IsNullOrWhiteSpace(register.GetProperty("summary").GetString()));
        Assert.True(register.GetProperty("responses").TryGetProperty("201", out _));
        var example = register.GetProperty("requestBody").GetProperty("content").GetProperty("application/json").GetProperty("example");
        Assert.Equal("user@example.com", example.GetProperty("email").GetString());
        Assert.True(paths.GetProperty("/api/categories").GetProperty("get").GetProperty("responses").TryGetProperty("403", out _));
        Assert.True(paths.GetProperty("/api/categories").GetProperty("post").GetProperty("responses").TryGetProperty("201", out _));
        Assert.True(paths.GetProperty("/api/categories/{id}").GetProperty("delete").GetProperty("responses").TryGetProperty("409", out _));
        var createTransaction = paths.GetProperty("/api/transactions").GetProperty("post");
        Assert.True(createTransaction.GetProperty("responses").TryGetProperty("201", out _));
        Assert.Equal("Expense", createTransaction.GetProperty("requestBody").GetProperty("content").GetProperty("application/json").GetProperty("example").GetProperty("type").GetString());
        Assert.True(paths.GetProperty("/api/transactions/{id}").GetProperty("put").GetProperty("responses").TryGetProperty("400", out _));
        Assert.True(paths.GetProperty("/api/transactions/{id}").GetProperty("delete").GetProperty("responses").TryGetProperty("204", out _));
        var ui = await client.GetAsync("/swagger/index.html");
        Assert.Equal(HttpStatusCode.OK, ui.StatusCode);
        Assert.Contains("swagger-ui-bundle.js", await ui.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/swagger/swagger-ui-bundle.js")).StatusCode);
    }

    [Theory]
    [InlineData("http://127.0.0.1:5173", true)]
    [InlineData("http://localhost:5173", true)]
    [InlineData("https://untrusted.example", false)]
    public async Task CorsPreflightPermitsOnlyConfiguredReactOrigins(string origin, bool allowed)
    {
        await using var factory = new ApiFactory(UnusedConnection);
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/categories");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        if (allowed) Assert.Equal(origin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        else Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }
}
