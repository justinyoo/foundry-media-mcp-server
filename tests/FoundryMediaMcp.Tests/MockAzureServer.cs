using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace FoundryMediaMcp.Tests;

internal sealed class MockAzureServer : IAsyncDisposable
{
    private static readonly MockResponse MissingContentLength = MockResponse.Json(
        """{"error":{"code":"no_content_length_header","message":"Content-Length header is required to make request."}}""", 400);
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource cancellation = new();
    private readonly ConcurrentBag<Task> connections = [];
    private readonly Task loop;
    private readonly Func<MockRequest, MockResponse> respond;

    public MockAzureServer(Func<MockRequest, MockResponse> respond)
    {
        this.respond = respond;
        listener.Start();
        Endpoint = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/";
        loop = RunAsync();
    }

    public string Endpoint { get; }
    public ConcurrentQueue<MockRequest> Requests { get; } = new();

    public async ValueTask DisposeAsync()
    {
        cancellation.Cancel();
        listener.Stop();
        await loop;
        await Task.WhenAll(connections.ToArray());
        cancellation.Dispose();
    }

    private async Task RunAsync()
    {
        try
        {
            while (true)
            {
                var client = await listener.AcceptTcpClientAsync(cancellation.Token);
                connections.Add(HandleAsync(client, cancellation.Token));
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (SocketException) when (cancellation.IsCancellationRequested)
        {
        }
    }

    private async Task HandleAsync(TcpClient client, CancellationToken token)
    {
        using (client)
        {
            var stream = client.GetStream();
            var first = await ReadLineAsync(stream, token) ?? throw new IOException("Missing request line.");
            var parts = first.Split(' ', 3);
            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            while (await ReadLineAsync(stream, token) is { Length: > 0 } line)
            {
                var separator = line.IndexOf(':');
                if (separator <= 0) throw new IOException("Invalid HTTP header.");
                headers[line[..separator]] = line[(separator + 1)..].Trim();
            }

            byte[] body;
            var chunked = headers.TryGetValue("Transfer-Encoding", out var encoding)
                && encoding.Contains("chunked", StringComparison.OrdinalIgnoreCase);
            if (chunked)
            {
                using var buffer = new MemoryStream();
                while (true)
                {
                    var sizeLine = await ReadLineAsync(stream, token) ?? throw new IOException("Missing chunk size.");
                    var size = int.Parse(sizeLine.Split(';')[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    if (size == 0)
                    {
                        while (await ReadLineAsync(stream, token) is { Length: > 0 }) { }
                        break;
                    }

                    var chunk = new byte[size];
                    await stream.ReadExactlyAsync(chunk, token);
                    await buffer.WriteAsync(chunk, token);
                    if (await ReadLineAsync(stream, token) != "") throw new IOException("Invalid chunk ending.");
                }

                body = buffer.ToArray();
            }
            else if (headers.TryGetValue("Content-Length", out var length))
            {
                body = new byte[int.Parse(length, CultureInfo.InvariantCulture)];
                await stream.ReadExactlyAsync(body, token);
            }
            else
            {
                body = [];
            }

            var request = new MockRequest(parts[0], parts[1], headers, body);
            Requests.Enqueue(request);
            // The MAI image API rejects bodies without Content-Length, so every tool is held to that rule.
            var response = chunked ? MissingContentLength : respond(request);
            var extra = response.Headers is null
                ? ""
                : string.Concat(response.Headers.Select(h => $"{h.Key}: {h.Value}\r\n"));
            var header = Encoding.ASCII.GetBytes(
                $"HTTP/1.1 {response.Status} Test\r\nContent-Type: {response.ContentType}\r\nContent-Length: {response.Body.Length}\r\nConnection: close\r\n{extra}\r\n");
            await stream.WriteAsync(header, token);
            await stream.WriteAsync(response.Body, token);
        }
    }

    private static async Task<string?> ReadLineAsync(Stream stream, CancellationToken token)
    {
        using var buffer = new MemoryStream();
        var one = new byte[1];
        while (true)
        {
            var count = await stream.ReadAsync(one, token);
            if (count == 0)
            {
                return buffer.Length == 0 ? null : throw new IOException("Incomplete HTTP line.");
            }

            if (one[0] == '\n')
            {
                var bytes = buffer.ToArray();
                var length = bytes.Length > 0 && bytes[^1] == '\r' ? bytes.Length - 1 : bytes.Length;
                return Encoding.ASCII.GetString(bytes, 0, length);
            }

            if (buffer.Length >= 65536) throw new IOException("HTTP line is too long.");
            buffer.WriteByte(one[0]);
        }
    }
}

internal sealed record MockRequest(string Method, string Path, Dictionary<string, string> Headers, byte[] Body)
{
    public string Text => Encoding.UTF8.GetString(Body);
}

internal sealed record MockResponse(
    int Status,
    byte[] Body,
    string ContentType = "application/json",
    Dictionary<string, string>? Headers = null)
{
    public static MockResponse Json(string body, int status = 200, Dictionary<string, string>? headers = null) =>
        new(status, Encoding.UTF8.GetBytes(body), Headers: headers);
}
