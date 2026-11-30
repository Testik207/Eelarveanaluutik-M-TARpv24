using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace Eelarveanaluutik.Tests;

internal static class CrudTestHelper
{
    public static async Task<HttpClient> CreateClientAsync(ApiFactory factory, UserRole role = UserRole.User)
    {
        var request = new RegisterRequest
        {
            Email = Guid.NewGuid().ToString("N") + "@example.com", DisplayName = "Test", Password = "correct-password"
        };
        var client = factory.CreateClient();
        AuthResponse authentication;
        if (role == UserRole.User)
        {
            var response = await client.PostAsJsonAsync("/api/auth/register", request);
            response.EnsureSuccessStatusCode();
            authentication = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
        }
        else
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<IAuthService>();
            await service.CreateAccountAsync(request, role);
            authentication = await service.LoginAsync(new LoginRequest { Email = request.Email, Password = request.Password });
        }
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authentication.AccessToken);
        return client;
    }

    public static async Task<CategoryDto> CreateCategoryAsync(HttpClient client, string name = "Food")
    {
        var response = await client.PostAsJsonAsync("/api/categories", new CategoryRequest { Name = name });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CategoryDto>())!;
    }
}
