using System.IO.Pipelines;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace FoundryMediaMcp.Tests;

public sealed class ProgressHeartbeatTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(50);

    [Fact]
    public async Task CallWithoutProgressTokenIsNotReported()
    {
        await using var server = await TestServer.StartAsync();

        await server.CallAsync(2, milliseconds: 300);

        Assert.Empty(await server.ReadProgressUntilResultAsync(2));
    }

    [Fact]
    public async Task ReportingStopsWithTheResult()
    {
        await using var server = await TestServer.StartAsync();

        await server.CallAsync(2, milliseconds: 300, progressToken: 7);

        var progress = await server.ReadProgressUntilResultAsync(2);
        Assert.NotEmpty(progress);
        Assert.All(progress, notification => Assert.Equal(7, notification.GetProperty("progressToken").GetInt32()));
        var values = progress.Select(notification => notification.GetProperty("progress").GetDouble()).ToArray();
        Assert.Equal(values.Order().Distinct(), values);
        await server.AssertSilentAsync();
    }

    [Fact]
    public async Task ResultIsNotJoinedToAnUnfinishedNotification()
    {
        // Each write takes longer than the time between the notification and the end of the call.
        await using var server = await TestServer.StartAsync(writeDelay: Interval);

        for (var id = 2; id < 6; id++)
        {
            await server.CallAsync(id, milliseconds: 70, progressToken: id);

            await server.ReadProgressUntilResultAsync(id);
        }
    }

    [Fact]
    public async Task ReportingStopsWhenTheCallIsCancelled()
    {
        await using var server = await TestServer.StartAsync();
        await server.CallAsync(2, milliseconds: 60000, progressToken: 7);
        Assert.Equal("notifications/progress", (await server.ReadAsync()).GetProperty("method").GetString());

        await server.SendAsync("""{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId":2}}""");
        // The server handles the cancellation in the background, so a few more notifications can arrive before it takes effect.
        await Task.Delay(Interval * 10, TestContext.Current.CancellationToken);
        await server.CallAsync(3, milliseconds: 0);

        await server.ReadProgressUntilResultAsync(3);
        await server.AssertSilentAsync();
    }

    private sealed class TestServer(IHost host, Stream input, StreamReader output) : IAsyncDisposable
    {
        public static async Task<TestServer> StartAsync(TimeSpan writeDelay = default)
        {
            var requests = new Pipe();
            var responses = new Pipe();
            var builder = Host.CreateEmptyApplicationBuilder(null);
            builder.Services.AddMcpServer()
                .WithStreamServerTransport(requests.Reader.AsStream(), new SlowStream(responses.Writer.AsStream(), writeDelay))
                .WithTools([McpServerTool.Create(
                    async (int milliseconds, CancellationToken cancellationToken) =>
                    {
                        await Task.Delay(milliseconds, cancellationToken);
                        return "done";
                    },
                    new McpServerToolCreateOptions { Name = "wait" })])
                .WithProgressHeartbeat(Interval);
            var host = builder.Build();
            await host.StartAsync(TestContext.Current.CancellationToken);

            var server = new TestServer(host, requests.Writer.AsStream(), new StreamReader(responses.Reader.AsStream()));
            await server.SendAsync("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-11-25","capabilities":{},"clientInfo":{"name":"test","version":"1"}}}""");
            Assert.Equal(1, (await server.ReadAsync()).GetProperty("id").GetInt32());
            await server.SendAsync("""{"jsonrpc":"2.0","method":"notifications/initialized"}""");
            return server;
        }

        public Task CallAsync(int id, int milliseconds, int? progressToken = null) => SendAsync(JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id,
            method = "tools/call",
            @params = new
            {
                name = "wait",
                arguments = new { milliseconds },
                _meta = progressToken is null ? null : new { progressToken }
            }
        }));

        public async Task SendAsync(string message)
        {
            await input.WriteAsync(System.Text.Encoding.UTF8.GetBytes(message + "\n"), TestContext.Current.CancellationToken);
            await input.FlushAsync(TestContext.Current.CancellationToken);
        }

        public async Task<JsonElement> ReadAsync()
        {
            var line = await output.ReadLineAsync(TestContext.Current.CancellationToken).AsTask()
                .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            return JsonElement.Parse(line!);
        }

        public async Task<List<JsonElement>> ReadProgressUntilResultAsync(int id)
        {
            var progress = new List<JsonElement>();
            while (true)
            {
                var message = await ReadAsync();
                if (message.TryGetProperty("id", out var responseId))
                {
                    Assert.Equal(id, responseId.GetInt32());
                    return progress;
                }

                Assert.Equal("notifications/progress", message.GetProperty("method").GetString());
                progress.Add(message.GetProperty("params"));
            }
        }

        public async Task AssertSilentAsync()
        {
            var next = output.ReadLineAsync(TestContext.Current.CancellationToken).AsTask();
            await Task.Delay(Interval * 6, TestContext.Current.CancellationToken);
            Assert.False(next.IsCompleted, "The server sent a message after the call ended.");
        }

        public async ValueTask DisposeAsync()
        {
            await host.StopAsync(CancellationToken.None);
            host.Dispose();
        }
    }

    /// <summary>Pauses after each write, like a client that reads slowly.</summary>
    private sealed class SlowStream(Stream inner, TimeSpan delay) : Stream
    {
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await inner.WriteAsync(buffer, cancellationToken);
            await inner.FlushAsync(cancellationToken);
            await Task.Delay(delay, cancellationToken);
        }

        public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);
        public override void Flush() => inner.Flush();
        public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
