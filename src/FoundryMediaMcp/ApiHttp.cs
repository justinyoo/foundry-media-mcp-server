using System.Net;
using System.Net.Http.Headers;

using ModelContextProtocol;

namespace FoundryMediaMcp;

internal sealed class ApiHttp(IHttpClientFactory factory, IEntraTokenProvider tokenProvider)
{
    public const string ClientName = "foundry";
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromMinutes(5);
    private static readonly string[] SensitiveHeaders = ["Authorization", "api-key", "Ocp-Apim-Subscription-Key"];

    public async Task<HttpResponseMessage> SendAsync(
        Func<HttpRequestMessage> createRequest,
        RequestAuth auth,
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
                var appliedToken = await ApplyAuthAsync(request, auth, deadline.Token);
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
                if (status == 401 && auth.IsEntra)
                {
                    tokenProvider.Invalidate(auth.EntraScope!, appliedToken);
                }

                var hint = status switch
                {
                    400 => "Check the request parameters.",
                    401 or 403 when auth.IsEntra => "Check Microsoft Entra ID sign-in, Azure RBAC roles, and custom subdomain endpoint.",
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

    internal async ValueTask<string?> ApplyAuthAsync(
        HttpRequestMessage request,
        RequestAuth auth,
        CancellationToken cancellationToken)
    {
        StripSensitiveHeaders(request.Headers);
        if (auth.IsEntra)
        {
            var token = await tokenProvider.GetTokenAsync(auth.EntraScope!, cancellationToken);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", $"{auth.BearerPrefix}{token}");
            return token;
        }

        request.Headers.Add(auth.HeaderName, auth.ApiKey!);
        return null;
    }

    internal static bool IsSameOrigin(Uri original, Uri target) =>
        Uri.Compare(
            original,
            target,
            UriComponents.SchemeAndServer,
            UriFormat.Unescaped,
            StringComparison.OrdinalIgnoreCase) == 0;

    internal static void StripSensitiveHeaders(HttpRequestHeaders headers)
    {
        headers.Authorization = null;
        foreach (var name in SensitiveHeaders)
        {
            headers.Remove(name);
        }
    }

    internal static bool IsSensitiveHeader(string name) =>
        SensitiveHeaders.Any(header => header.Equals(name, StringComparison.OrdinalIgnoreCase));

    internal static HttpRequestMessage CreateRedirectRequest(
        HttpMethod method,
        Uri currentUri,
        Uri location,
        HttpRequestHeaders? sourceHeaders = null)
    {
        var targetUri = location.IsAbsoluteUri ? location : new Uri(currentUri, location);
        if (!string.IsNullOrEmpty(targetUri.UserInfo)
            || (targetUri.Scheme != Uri.UriSchemeHttps
                && !(targetUri.Scheme == Uri.UriSchemeHttp && targetUri.IsLoopback))
            || (currentUri.Scheme == Uri.UriSchemeHttps && targetUri.Scheme != Uri.UriSchemeHttps))
        {
            throw new McpException("The service returned an unsafe redirect location.");
        }

        var redirect = new HttpRequestMessage(method, targetUri);
        if (sourceHeaders is not null)
        {
            var sameOrigin = IsSameOrigin(currentUri, targetUri);
            foreach (var header in sourceHeaders)
            {
                if (!sameOrigin && IsSensitiveHeader(header.Key))
                {
                    continue;
                }

                redirect.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }

            if (!sameOrigin)
            {
                StripSensitiveHeaders(redirect.Headers);
            }
        }

        return redirect;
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
