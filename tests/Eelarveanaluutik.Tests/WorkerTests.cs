using System.Net;
using System.Net.Http.Json;
using Eelarveanaluutik.Contracts;
using Eelarveanaluutik.Worker;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace Eelarveanaluutik.Tests;

public class WorkerApiClientTests
{
    private static readonly UserDto Service = new(Guid.NewGuid(), "service@example.com", "Worker", "Service");
    private static AuthResponse Login(DateTime expires, string token = "token") => new(token, expires, Service);
    private static HttpResponseMessage Json<T>(T body, HttpStatusCode status = HttpStatusCode.OK) => new(status) { Content = JsonContent.Create(body) };

    [Fact]
    public async Task ReusesTokensSendsBearerHeadersAndRenewsBeforeExpiry()
    {
        var time = new TestTimeProvider();
        var loginCount = 0;
        var handler = new Handler(async (request, token) =>
        {
            if (request.RequestUri!.AbsolutePath == "/api/auth/login")
            {
                var body = await request.Content!.ReadFromJsonAsync<LoginRequest>(token);
                Assert.Equal("service@example.com", body!.Email);
                loginCount++;
                return Json(Login(time.Now.UtcDateTime.AddMinutes(1)));
            }
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal("token", request.Headers.Authorization?.Parameter);
            return Json(Array.Empty<PendingImportDto>());
        });
        var client = Create(handler, time);
        await client.GetPendingAsync(default);
        await client.GetPendingAsync(default);
        Assert.Equal(1, loginCount);
        time.Now = time.Now.AddMinutes(1);
        await client.GetPendingAsync(default);
        Assert.Equal(2, loginCount);
    }

    [Fact]
    public async Task RefreshesRejectedTokenOnceAndUsesBatchEndpoint()
    {
        var time = new TestTimeProvider();
        var logins = 0;
        var batches = 0;
        var id = Guid.NewGuid();
        var handler = new Handler((request, _) =>
        {
            if (request.RequestUri!.AbsolutePath == "/api/auth/login") return Task.FromResult(Json(Login(time.Now.UtcDateTime.AddHours(1), "token" + ++logins)));
            Assert.Equal($"/api/imports/{id}/process-batch?size=100", request.RequestUri.PathAndQuery);
            Assert.Equal(HttpMethod.Post, request.Method);
            if (++batches == 1) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
            Assert.Equal("token2", request.Headers.Authorization!.Parameter);
            return Task.FromResult(Json(Progress(id, 1, "Completed")));
        });
        var result = await Create(handler, time).ProcessBatchAsync(id, default);
        Assert.Equal("Completed", result.Status);
        Assert.Equal(2, batches);
        Assert.Equal(2, logins);
    }

    [Fact]
    public async Task RejectsWrongRoleAndDoesNotRetryUnauthorizedForever()
    {
        var time = new TestTimeProvider();
        var requests = 0;
        var handler = new Handler((request, _) =>
        {
            requests++;
            return Task.FromResult(request.RequestUri!.AbsolutePath.EndsWith("login")
                ? Json(Login(time.Now.UtcDateTime.AddHours(1))) : new HttpResponseMessage(HttpStatusCode.Unauthorized));
        });
        await Assert.ThrowsAsync<HttpRequestException>(() => Create(handler, time).GetPendingAsync(default));
        Assert.Equal(4, requests);
        var wrongRole = new Handler((_, _) => Task.FromResult(Json(new AuthResponse("token", time.Now.UtcDateTime.AddHours(1), Service with { Role = "User" }))));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Create(wrongRole, time).GetPendingAsync(default));
    }

    [Fact]
    public async Task PropagatesCancellationToHttpRequests()
    {
        using var source = new CancellationTokenSource();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new Handler(async (_, token) => { entered.SetResult(); await Task.Delay(Timeout.Infinite, token); return new HttpResponseMessage(); });
        var pending = Create(handler, new TestTimeProvider()).GetPendingAsync(source.Token);
        await entered.Task;
        source.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }

    private static ImportApiClient Create(Handler handler, TimeProvider time)
    {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(x => x.CreateClient(ImportApiClient.ClientName)).Returns(() => new HttpClient(handler, false) { BaseAddress = new Uri("http://localhost/") });
        return new ImportApiClient(factory.Object, Options.Create(new ImportApiOptions { Email = "service@example.com", Password = "private-test-password" }), time);
    }
    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request, cancellationToken);
    }
    private sealed class TestTimeProvider : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
    internal static ImportDto Progress(Guid id, int processed, string status) => new(id, "sample.csv", status, 200, processed, 0, DateTime.UtcNow, null, []);
}

public class WorkerQueueTests
{
    [Fact]
    public async Task ProcessesSuccessiveBatchesAndContinuesAfterATemporaryImportFailure()
    {
        var failed = Guid.NewGuid(); var healthy = Guid.NewGuid();
        var api = new Mock<IImportApiClient>(MockBehavior.Strict);
        api.Setup(x => x.GetPendingAsync(default)).ReturnsAsync(new[] { new PendingImportDto(failed), new PendingImportDto(healthy) });
        api.Setup(x => x.ProcessBatchAsync(failed, default)).ThrowsAsync(new HttpRequestException("Temporary API failure", null, HttpStatusCode.ServiceUnavailable));
        api.SetupSequence(x => x.ProcessBatchAsync(healthy, default))
            .ReturnsAsync(WorkerApiClientTests.Progress(healthy, 100, "Processing"))
            .ReturnsAsync(WorkerApiClientTests.Progress(healthy, 200, "Completed"));
        await new ImportQueueProcessor(api.Object, NullLogger<ImportQueueProcessor>.Instance).RunOnceAsync(default);
        api.Verify(x => x.ProcessBatchAsync(healthy, default), Times.Exactly(2));
    }

    [Fact]
    public async Task StopsAnImportThatMakesNoProgressAndPropagatesCancellation()
    {
        var id = Guid.NewGuid();
        var api = new Mock<IImportApiClient>(MockBehavior.Strict);
        api.Setup(x => x.GetPendingAsync(default)).ReturnsAsync(new[] { new PendingImportDto(id) });
        api.Setup(x => x.ProcessBatchAsync(id, default)).ReturnsAsync(WorkerApiClientTests.Progress(id, 10, "Processing"));
        var processor = new ImportQueueProcessor(api.Object, NullLogger<ImportQueueProcessor>.Instance);
        await processor.RunOnceAsync(default);
        api.Verify(x => x.ProcessBatchAsync(id, default), Times.Exactly(2));
        using var source = new CancellationTokenSource(); source.Cancel();
        api.Setup(x => x.GetPendingAsync(source.Token)).ReturnsAsync(new[] { new PendingImportDto(id) });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => processor.RunOnceAsync(source.Token));
    }
}
