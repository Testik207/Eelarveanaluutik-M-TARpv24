using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Eelarveanaluutik.Contracts;
using Microsoft.Extensions.Options;

namespace Eelarveanaluutik.Worker;

public interface IImportApiClient
{
    Task<IReadOnlyList<PendingImportDto>> GetPendingAsync(CancellationToken cancellationToken);
    Task<ImportDto> ProcessBatchAsync(Guid id, CancellationToken cancellationToken);
}

public class ImportApiClient(IHttpClientFactory clients, IOptions<ImportApiOptions> configured, TimeProvider time) : IImportApiClient, IMonthlyReportApiClient
{
    public const string ClientName = "ImportApi";
    private AuthResponse? authentication;

    public Task<IReadOnlyList<PendingImportDto>> GetPendingAsync(CancellationToken cancellationToken) =>
        SendAsync<IReadOnlyList<PendingImportDto>>(HttpMethod.Get, "api/imports/pending", cancellationToken);

    public Task<ImportDto> ProcessBatchAsync(Guid id, CancellationToken cancellationToken) =>
        SendAsync<ImportDto>(HttpMethod.Post, $"api/imports/{id}/process-batch?size=100", cancellationToken);

    public Task<MonthlyReportRunDto> CreateMonthlyReportsAsync(string month, CancellationToken cancellationToken) =>
        SendAsync<MonthlyReportRunDto>(HttpMethod.Post, "api/reports/monthly", cancellationToken, new MonthlyReportRequest { Month = month });

    private async Task<T> SendAsync<T>(HttpMethod method, string path, CancellationToken cancellationToken, object? body = null)
    {
        using var client = clients.CreateClient(ClientName);
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var token = await GetTokenAsync(client, cancellationToken);
            using var request = new HttpRequestMessage(method, path);
            if (body is not null) request.Content = JsonContent.Create(body);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await client.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.Unauthorized && attempt == 0)
            {
                authentication = null;
                continue;
            }
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<T>(cancellationToken) ?? throw new InvalidOperationException("The API returned an empty response.");
        }
        throw new InvalidOperationException("API authentication failed.");
    }

    private async Task<string> GetTokenAsync(HttpClient client, CancellationToken cancellationToken)
    {
        if (authentication is not null && authentication.ExpiresAtUtc > time.GetUtcNow().UtcDateTime.AddSeconds(30))
            return authentication.AccessToken;
        using var response = await client.PostAsJsonAsync("api/auth/login", new LoginRequest
        {
            Email = configured.Value.Email, Password = configured.Value.Password
        }, cancellationToken);
        response.EnsureSuccessStatusCode();
        var account = await response.Content.ReadFromJsonAsync<AuthResponse>(cancellationToken) ?? throw new InvalidOperationException("The API returned an empty login response.");
        if (account.User.Role != "Service" || string.IsNullOrWhiteSpace(account.AccessToken) || account.ExpiresAtUtc <= time.GetUtcNow().UtcDateTime)
            throw new InvalidOperationException("Configure a valid Service account for the Worker.");
        authentication = account;
        return account.AccessToken;
    }
}
