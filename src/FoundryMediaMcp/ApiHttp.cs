using System.Net;
using System.Net.Http.Headers;
using ModelContextProtocol;

namespace FoundryMediaMcp;

internal sealed class ApiHttp(IHttpClientFactory factory)
{
    public const string ClientName = "foundry";
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromMinutes(5);

    public async Task<HttpResponseMessage> SendAsync(
        Func<HttpRequestMessage> createRequest,
        string service,
        CancellationToken cancellationToken)
    {
        using var client = factory.CreateClient(ClientName);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(RequestTimeout);

        try
        {
            for (var attempt = 1; ; attempt++)
            {
                using var request = createRequest();
                var response = await client.SendAsync(request, deadline.Token);
                if (response.IsSuccessStatusCode)
                {
                    return response;
                }

                if (response.StatusCode == HttpStatusCode.TooManyRequests && attempt < 3)
                {
                    var delay = RetryDelay(response.Headers.RetryAfter, attempt, DateTimeOffset.UtcNow);
                    response.Dispose();
                    await Task.Delay(delay, deadline.Token);
                    continue;
                }

                var status = (int)response.StatusCode;
                response.Dispose();
                var hint = status switch
                {
                    400 => "Check the request parameters.",
                    401 or 403 => "Check the API key, resource permissions, and region.",
                    404 => "Check the endpoint and deployment name.",
                    429 => "Rate limit exceeded after retries. Wait before trying again.",
                    _ => "The service returned an error."
                };
                throw new McpException($"{service} returned HTTP {status}. {hint}");
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new McpException($"{service} timed out.");
        }
        catch (HttpRequestException)
        {
            throw new McpException($"{service} could not be reached. Check the endpoint and network.");
        }
    }

    internal static TimeSpan RetryDelay(RetryConditionHeaderValue? retryAfter, int attempt, DateTimeOffset now)
    {
        var delay = retryAfter?.Delta
            ?? (retryAfter?.Date is { } date ? date - now : TimeSpan.FromSeconds(10 * attempt));
        if (delay < TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        return delay > TimeSpan.FromSeconds(60) ? TimeSpan.FromSeconds(60) : delay;
    }
}
