using System.Net;
using System.Net.Http.Headers;

using ModelContextProtocol;

namespace FoundryMediaMcp;

internal sealed class ApiHttp(IHttpClientFactory factory, IEntraTokenProvider tokenProvider)
{
    public const string ClientName = "foundry";
    private const int MaxRedirects = 5;
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromMinutes(5);
    private static readonly string[] SensitiveHeaders = ["Authorization", "api-key", "Ocp-Apim-Subscription-Key"];

    public Task<HttpResponseMessage> SendAsync(
        Func<HttpRequestMessage> createRequest,
        RequestAuth auth,
        string service,
        CancellationToken cancellationToken,
        Func<HttpResponseMessage, CancellationToken, Task<string?>>? describeError = null) =>
        RunAsync(service, (client, token) => SendWithRetryAsync(
            client, createRequest, auth, service, followRedirects: false, describeError, token), cancellationToken);

    /// <summary>
    /// Streams a file that the service linked to. Credentials are sent only while every hop stays on the
    /// origin of <paramref name="endpoint"/>.
    /// </summary>
    public Task<T> DownloadAsync<T>(
        Uri endpoint,
        Uri source,
        RequestAuth auth,
        string service,
        Func<Stream, CancellationToken, Task<T>> consume,
        CancellationToken cancellationToken,
        Func<HttpResponseMessage, CancellationToken, Task<string?>>? describeError = null)
    {
        EnsureSafeTarget(endpoint, source);
        RequestAuth? sourceAuth = IsSameOrigin(endpoint, source) ? auth : null;
        return RunAsync(service, async (client, token) =>
        {
            using var response = await SendWithRetryAsync(
                client, () => new HttpRequestMessage(HttpMethod.Get, source), sourceAuth, service,
                followRedirects: true, describeError, token);
            await using var content = await response.Content.ReadAsStreamAsync(token);
            return await consume(content, token);
        }, cancellationToken);
    }

    private async Task<T> RunAsync<T>(
        string service,
        Func<HttpClient, CancellationToken, Task<T>> action,
        CancellationToken cancellationToken)
    {
        using var client = factory.CreateClient(ClientName);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(RequestTimeout);

        try
        {
            return await action(client, deadline.Token);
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

    private async Task<HttpResponseMessage> SendWithRetryAsync(
        HttpClient client,
        Func<HttpRequestMessage> createRequest,
        RequestAuth? auth,
        string service,
        bool followRedirects,
        Func<HttpResponseMessage, CancellationToken, Task<string?>>? describeError,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            using var request = createRequest();
            OpenSsl.EnsureAvailableFor(request.RequestUri!);
            // JSON content has no known length and would be sent chunked, which the MAI image API rejects.
            // Content that knows its length, such as file uploads, keeps streaming.
            if (request.Content is { Headers.ContentLength: null } content)
            {
                await content.LoadIntoBufferAsync(cancellationToken);
            }

            var appliedToken = auth is { } value ? await ApplyAuthAsync(request, value, cancellationToken) : null;
            var response = followRedirects
                ? await SendFollowingRedirectsAsync(client, request, service, cancellationToken)
                : await client.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return response;
            }

            if (response.StatusCode == HttpStatusCode.TooManyRequests && attempt < 3)
            {
                var delay = RetryDelay(response.Headers.RetryAfter, attempt, DateTimeOffset.UtcNow);
                response.Dispose();
                await Task.Delay(delay, cancellationToken);
                continue;
            }

            var status = (int)response.StatusCode;
            string? description;
            using (response)
            {
                description = describeError is null ? null : await describeError(response, cancellationToken);
            }

            if (status == 401 && auth is { IsEntra: true } entra)
            {
                tokenProvider.Invalidate(entra.EntraScope!, appliedToken);
            }

            var hint = description ?? status switch
            {
                400 => "Check the request parameters.",
                401 or 403 when auth is { IsEntra: true } => "Check Microsoft Entra ID sign-in, Azure RBAC roles, and custom subdomain endpoint.",
                401 or 403 when auth is not null => "Check the API key, resource permissions, and region.",
                404 => "Check the endpoint and deployment name.",
                429 => "Rate limit exceeded after retries. Wait before trying again.",
                _ => "The service returned an error."
            };
            throw new McpException($"{service} returned HTTP {status}. {hint}");
        }
    }

    private static async Task<HttpResponseMessage> SendFollowingRedirectsAsync(
        HttpClient client,
        HttpRequestMessage initialRequest,
        string service,
        CancellationToken cancellationToken)
    {
        var request = initialRequest;
        try
        {
            for (var redirects = 0; ; redirects++)
            {
                var response = await client.SendAsync(
                    request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                if (response.StatusCode is not (HttpStatusCode.MovedPermanently or HttpStatusCode.Found
                        or HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
                    || response.Headers.Location is not { } location)
                {
                    return response;
                }

                response.Dispose();
                if (redirects == MaxRedirects)
                {
                    throw new McpException($"{service} redirected too many times.");
                }

                // Each hop copies only what the previous one carried, so credentials dropped for another
                // origin are never restored by a later redirect.
                var next = CreateRedirectRequest(HttpMethod.Get, request.RequestUri!, location, request.Headers);
                if (request != initialRequest)
                {
                    request.Dispose();
                }

                request = next;
                OpenSsl.EnsureAvailableFor(request.RequestUri!);
            }
        }
        finally
        {
            if (request != initialRequest)
            {
                request.Dispose();
            }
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
        EnsureSafeTarget(currentUri, targetUri);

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

    private static void EnsureSafeTarget(Uri currentUri, Uri targetUri)
    {
        if (!string.IsNullOrEmpty(targetUri.UserInfo)
            || (targetUri.Scheme != Uri.UriSchemeHttps
                && !(targetUri.Scheme == Uri.UriSchemeHttp && targetUri.IsLoopback))
            || (currentUri.Scheme == Uri.UriSchemeHttps && targetUri.Scheme != Uri.UriSchemeHttps))
        {
            throw new McpException("The service returned an unsafe download or redirect location.");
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
