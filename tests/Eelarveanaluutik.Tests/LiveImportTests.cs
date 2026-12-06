using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Eelarveanaluutik.Api.Live;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Repositories;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Eelarveanaluutik.Tests;

[Trait("Category", "PostgreSQL")]
public class LiveImportTests(PostgreSqlFixture fixture) : IClassFixture<PostgreSqlFixture>
{
    [PostgreSqlFact]
    public async Task WebSocketEventsAreSentOnlyToTheImportOwnerAfterSaving()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var owner = await CrudTestHelper.CreateClientAsync(factory);
        using var other = await CrudTestHelper.CreateClientAsync(factory);
        using var worker = await CrudTestHelper.CreateClientAsync(factory, UserRole.Service);
        await CrudTestHelper.CreateCategoryAsync(owner, "Food");
        await CrudTestHelper.CreateCategoryAsync(other, "Food");
        await using var ownSocket = await SocketReader.ConnectAsync(factory, owner.DefaultRequestHeaders.Authorization!.Parameter!);
        await using var otherSocket = await SocketReader.ConnectAsync(factory, other.DefaultRequestHeaders.Authorization!.Parameter!);
        var ownImport = await UploadAsync(owner);
        var response = await worker.PostAsync($"/api/imports/{ownImport.Id}/process-batch", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var progress = await ownSocket.NextInvocationAsync();
        Assert.Equal("ImportProgress", progress.GetProperty("target").GetString());
        Assert.Equal(ownImport.Id, progress.GetProperty("arguments")[0].GetProperty("importId").GetGuid());
        Assert.Equal(1, progress.GetProperty("arguments")[0].GetProperty("processed").GetInt32());
        Assert.Equal("ImportCompleted", (await ownSocket.NextInvocationAsync()).GetProperty("target").GetString());
        Assert.Equal(1, (await owner.GetFromJsonAsync<PageResult<TransactionDto>>("/api/transactions"))!.TotalCount);
        // If another user had received the first import's events, their first queued message would contain the wrong ID.
        var otherImport = await UploadAsync(other);
        Assert.Equal(HttpStatusCode.OK, (await worker.PostAsync($"/api/imports/{otherImport.Id}/process-batch", null)).StatusCode);
        var otherProgress = await otherSocket.NextInvocationAsync();
        Assert.Equal(otherImport.Id, otherProgress.GetProperty("arguments")[0].GetProperty("importId").GetGuid());
        Assert.Equal("ImportCompleted", (await otherSocket.NextInvocationAsync()).GetProperty("target").GetString());
    }

    [PostgreSqlFact]
    public async Task QueryTokensAreAcceptedOnlyForTheHubAndServiceCannotSubscribe()
    {
        await using var factory = new ApiFactory(fixture.ConnectionString);
        using var owner = await CrudTestHelper.CreateClientAsync(factory);
        using var worker = await CrudTestHelper.CreateClientAsync(factory, UserRole.Service);
        using var client = factory.CreateClient();
        var token = owner.DefaultRequestHeaders.Authorization!.Parameter;
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/categories?access_token=" + token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/ws/import/negotiate?negotiateVersion=1", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/ws/import/negotiate?negotiateVersion=1&access_token=" + token, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await worker.PostAsync("/ws/import/negotiate?negotiateVersion=1", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/ws/import/negotiate?negotiateVersion=1&access_token=invalid", null)).StatusCode);
    }

    private static async Task<ImportDto> UploadAsync(HttpClient client)
    {
        using var response = await ImportUploadTests.UploadAsync(client, "date,amount,type,description,category\n2026-12-03,1,Expense,Rimi,Food\n");
        return (await response.Content.ReadFromJsonAsync<ImportDto>())!;
    }

    private sealed class SocketReader(WebSocket socket) : IAsyncDisposable
    {
        private string pending = "";
        public static async Task<SocketReader> ConnectAsync(ApiFactory factory, string token)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var socket = await factory.Server.CreateWebSocketClient().ConnectAsync(new Uri("ws://localhost/ws/import?access_token=" + token), timeout.Token);
            await socket.SendAsync(Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e"), WebSocketMessageType.Text, true, timeout.Token);
            var reader = new SocketReader(socket);
            var handshake = await reader.ReadAsync(timeout.Token);
            Assert.False(handshake.TryGetProperty("error", out _));
            return reader;
        }
        public async Task<JsonElement> NextInvocationAsync()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (true)
            {
                var message = await ReadAsync(timeout.Token);
                if (message.GetProperty("type").GetInt32() == 1) return message;
            }
        }
        private async Task<JsonElement> ReadAsync(CancellationToken cancellationToken)
        {
            var buffer = new byte[4096];
            while (!pending.Contains('\u001e'))
            {
                var received = await socket.ReceiveAsync(buffer, cancellationToken);
                if (received.MessageType == WebSocketMessageType.Close) throw new IOException("Socket closed before receiving an event.");
                pending += Encoding.UTF8.GetString(buffer, 0, received.Count);
            }
            var index = pending.IndexOf('\u001e');
            using var json = JsonDocument.Parse(pending[..index]);
            pending = pending[(index + 1)..];
            return json.RootElement.Clone();
        }
        public ValueTask DisposeAsync() { socket.Abort(); socket.Dispose(); return ValueTask.CompletedTask; }
    }
}

public class ImportNotificationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProcessorPublishesOnlyAfterASuccessfulCommit(bool fail)
    {
        var import = new CsvImport { UserId = Guid.NewGuid(), TotalRows = 1 };
        var category = new Category { Name = "Food", NormalizedName = "FOOD" };
        var row = new CsvImportRow { RawData = JsonSerializer.Serialize(new ImportRowData("2026-12-03", "1", "Expense", "Rimi", "Food")) };
        var committed = false;
        var batch = new Mock<IImportBatch>();
        batch.SetupGet(x => x.Import).Returns(import);
        batch.SetupGet(x => x.Rows).Returns(new[] { row });
        batch.SetupGet(x => x.Categories).Returns(new[] { category });
        batch.Setup(x => x.CommitAsync(default)).Returns(() =>
        {
            if (fail) throw new InvalidOperationException("Save failed");
            committed = true;
            return Task.CompletedTask;
        });
        var repository = new Mock<IImportRepository>();
        repository.Setup(x => x.BeginBatchAsync(import.Id, 100, default)).ReturnsAsync(batch.Object);
        repository.Setup(x => x.GetForUserAsync(import.UserId, import.Id, default)).ReturnsAsync(import);
        var notifier = new Mock<IImportNotifier>();
        notifier.Setup(x => x.PublishAsync(import.UserId, It.IsAny<ImportDto>())).Callback(() => Assert.True(committed)).Returns(Task.CompletedTask);
        var processor = new ImportProcessor(repository.Object, notifier.Object);
        if (fail) await Assert.ThrowsAsync<InvalidOperationException>(() => processor.ProcessBatchAsync(import.Id, 100));
        else await processor.ProcessBatchAsync(import.Id, 100);
        notifier.Verify(x => x.PublishAsync(import.UserId, It.IsAny<ImportDto>()), fail ? Times.Never() : Times.Once());
    }

    [Fact]
    public async Task NotifierTargetsTheUserGroupAndToleratesTransportFailure()
    {
        var user = Guid.NewGuid();
        var proxy = new Mock<IClientProxy>();
        proxy.Setup(x => x.SendCoreAsync(It.IsAny<string>(), It.IsAny<object?[]>(), It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("Disconnected"));
        var clients = new Mock<IHubClients>();
        clients.Setup(x => x.Group(ImportHub.UserGroup(user))).Returns(proxy.Object);
        var hub = new Mock<IHubContext<ImportHub>>(); hub.SetupGet(x => x.Clients).Returns(clients.Object);
        await new ImportNotifier(hub.Object, NullLogger<ImportNotifier>.Instance).PublishAsync(user, WorkerApiClientTests.Progress(Guid.NewGuid(), 100, "Completed"));
        clients.Verify(x => x.Group("user-" + user.ToString("D")), Times.Once());
        proxy.Verify(x => x.SendCoreAsync("ImportProgress", It.IsAny<object?[]>(), It.IsAny<CancellationToken>()), Times.Once());
    }
}
