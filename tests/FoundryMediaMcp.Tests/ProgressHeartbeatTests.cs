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

        await server.SendAsync("""{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"wait","arguments":{"milliseconds":300}}}""");

        Assert.Equal(2, (await server.ReadAsync()).GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task ReportingStopsWithTheResult()
    {
        await using var server = await TestServer.StartAsync();

        await server.SendAsync("""{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"wait","arguments":{"milliseconds":300},"_meta":{"progressToken":7}}}""");

        var values = new List<double>();
        var message = await server.ReadAsync();
        for (; message.TryGetProperty("method", out var method); message = await server.ReadAsync())
        {
            Assert.Equal("notifications/progress", method.GetString());
            Assert.Equal(7, message.GetProperty("params").GetProperty("progressToken").GetInt32());
            values.Add(message.GetProperty("params").GetProperty("progress").GetDouble());
        }

        Assert.Equal(2, message.GetProperty("id").GetInt32());
        Assert.NotEmpty(values);
        Assert.Equal(values.Order().Distinct(), values);
        await server.AssertSilentAsync();
    }

    [Fact]
    public async Task ReportingStopsWhenTheCallIsCancelled()
    {
        await using var server = await TestServer.StartAsync();
        await server.SendAsync("""{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"wait","arguments":{"milliseconds":60000},"_meta":{"progressToken":"c"}}}""");
        Assert.Equal("notifications/progress", (await server.ReadAsync()).GetProperty("method").GetString());

        await server.SendAsync("""{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId":2}}""");
        await server.SendAsync("""{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"wait","arguments":{"milliseconds":0}}}""");

        while (!(await server.ReadAsync()).TryGetProperty("id", out var id) || id.GetInt32() != 3)
        {
        }

        await server.AssertSilentAsync();
    }

    private sealed class TestServer(IHost host, Stream input, StreamReader output) : IAsyncDisposable
    {
        public static async Task<TestServer> StartAsync()
        {
            var requests = new Pipe();
            var responses = new Pipe();
            var builder = Host.CreateEmptyApplicationBuilder(null);
            builder.Services.AddMcpServer()
                .WithStreamServerTransport(requests.Reader.AsStream(), responses.Writer.AsStream())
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
}
