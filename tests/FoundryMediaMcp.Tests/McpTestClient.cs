using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace FoundryMediaMcp.Tests;

internal sealed class McpTestClient : IAsyncDisposable
{
    private readonly Process process;
    private readonly Task<string> standardError;
    private int nextId;
    private string? stoppedError;

    private McpTestClient(Process process)
    {
        this.process = process;
        standardError = process.StandardError.ReadToEndAsync();
    }

    public static async Task<McpTestClient> StartAsync(IReadOnlyDictionary<string, string> variables)
    {
        var start = CreateStartInfo();
        foreach (var name in new[]
        {
            "FOUNDRY_AUTH_MODE", "FOUNDRY_ENDPOINT", "FOUNDRY_API_KEY", "MAI_IMAGE_DEPLOYMENT",
            "VIDEO_ENDPOINT", "VIDEO_KEY", "FAL_KLING_V3_PRO_DEPLOYMENT", "FAL_LTX_2_5_FAST_DEPLOYMENT",
            "FAL_LTX_2_5_PRO_DEPLOYMENT", "FAL_MINIMAX_H3_MAX_DEPLOYMENT", "FAL_MINIMAX_H3_MAX_TURBO_DEPLOYMENT",
            "SPEECH_ENDPOINT", "SPEECH_REGION", "SPEECH_KEY", "SPEECH_RESOURCE_ID",
            "FOUNDRY_MEDIA_OUTPUT_DIR", "FOUNDRY_MEDIA_INPUT_DIR",
            "AZURE_TENANT_ID", "AZURE_CLIENT_ID", "AZURE_CLIENT_SECRET",
            "AZURE_CLIENT_CERTIFICATE_PATH", "AZURE_CLIENT_CERTIFICATE_PASSWORD",
            "AZURE_CLIENT_SEND_CERTIFICATE_CHAIN"
        })
        {
            start.Environment.Remove(name);
        }

        // Keeps a developer's real .env out of test servers unless a test supplies its own file.
        start.Environment["FOUNDRY_MEDIA_ENV_FILE"] = Path.Combine(Path.GetTempPath(), $"foundry-media-mcp-missing-{Guid.NewGuid():N}.env");

        foreach (var (name, value) in variables)
        {
            start.Environment[name] = value;
        }

        var process = Process.Start(start) ?? throw new InvalidOperationException("Failed to start the MCP server.");
        var client = new McpTestClient(process);
        try
        {
            var result = await client.RequestAsync("initialize", new
            {
                protocolVersion = "2025-11-25",
                capabilities = new { },
                clientInfo = new { name = "foundry-media-mcp-tests", version = "1" }
            });
            Assert.True(result.TryGetProperty("result", out _), result.ToString());
            await client.NotifyAsync("notifications/initialized");
            return client;
        }
        catch
        {
            await client.DisposeAsync();
            throw;
        }
    }

    /// <summary>Starts the server under test with arguments instead of as an MCP server, and returns what it wrote.</summary>
    public static async Task<(int ExitCode, string Output)> RunAsync(params string[] arguments)
    {
        var start = CreateStartInfo();
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException("Failed to start the server.");
        process.StandardInput.Close();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var error = process.StandardError.ReadToEndAsync(timeout.Token);
        var output = await process.StandardOutput.ReadToEndAsync(timeout.Token);
        await process.WaitForExitAsync(timeout.Token);
        Assert.Empty(await error);
        return (process.ExitCode, output);
    }

    private static ProcessStartInfo CreateStartInfo()
    {
        var executable = Environment.GetEnvironmentVariable("FOUNDRY_MEDIA_TEST_EXECUTABLE");
        var start = new ProcessStartInfo
        {
            FileName = string.IsNullOrEmpty(executable) ? "dotnet" : executable,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            CreateNoWindow = true
        };
        if (string.IsNullOrEmpty(executable))
        {
            start.ArgumentList.Add(typeof(FoundrySettings).Assembly.Location);
        }

        return start;
    }

    public async Task<JsonElement> ListToolsAsync()
    {
        var response = await RequestAsync("tools/list", new { });
        return response.GetProperty("result").GetProperty("tools");
    }

    public async Task<JsonElement> CallToolAsync(string name, object arguments)
    {
        var response = await RequestAsync("tools/call", new { name, arguments });
        Assert.True(response.TryGetProperty("result", out var result), response.ToString());
        return result;
    }

    public int LastRequestId => nextId;
    public List<JsonElement> ProgressNotifications { get; } = [];

    public Task<JsonElement> BeginToolCallAsync(string name, object arguments, CancellationToken cancellationToken) =>
        RequestAsync("tools/call", new { name, arguments }, cancellationToken);

    public Task<JsonElement> CallToolWithProgressAsync(string name, object arguments, string progressToken) =>
        RequestAsync("tools/call", new { name, arguments, _meta = new { progressToken } });

    public Task CancelAsync(int id) =>
        WriteAsync(new { jsonrpc = "2.0", method = "notifications/cancelled", @params = new { requestId = id } });

    public async Task<string> StopAsync()
    {
        if (stoppedError is not null)
        {
            return stoppedError;
        }

        process.StandardInput.Close();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            throw new TimeoutException("The MCP process did not exit after stdin was closed.");
        }

        var remaining = await process.StandardOutput.ReadToEndAsync();
        foreach (var line in remaining.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            using var _ = JsonDocument.Parse(line);
        }

        stoppedError = await standardError;
        Assert.Equal(0, process.ExitCode);
        return stoppedError;
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await StopAsync();
        }
        finally
        {
            process.Dispose();
        }
    }

    private async Task<JsonElement> RequestAsync(string method, object parameters, CancellationToken cancellationToken = default)
    {
        var id = ++nextId;
        await WriteAsync(new { jsonrpc = "2.0", id, method, @params = parameters });
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        while (true)
        {
            var line = await process.StandardOutput.ReadLineAsync(timeout.Token);
            if (line is null)
            {
                throw new InvalidOperationException($"The MCP process exited while waiting for {method}.");
            }

            using var message = JsonDocument.Parse(line);
            if (message.RootElement.TryGetProperty("id", out var responseId)
                && responseId.ValueKind == JsonValueKind.Number && responseId.GetInt32() == id)
            {
                return message.RootElement.Clone();
            }

            if (message.RootElement.TryGetProperty("method", out var notification)
                && notification.GetString() == "notifications/progress")
            {
                ProgressNotifications.Add(message.RootElement.GetProperty("params").Clone());
            }
        }
    }

    private Task NotifyAsync(string method) => WriteAsync(new { jsonrpc = "2.0", method });

    private async Task WriteAsync(object message)
    {
        var json = JsonSerializer.Serialize(message);
        await process.StandardInput.WriteLineAsync(json);
        await process.StandardInput.FlushAsync();
    }
}
