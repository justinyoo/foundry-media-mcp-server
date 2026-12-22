using System.Net;
using System.Net.Http.Headers;
using ModelContextProtocol;

namespace FoundryMediaMcp.Tests;

public sealed class ApiHttpTests
{
    private static readonly RequestAuth DefaultApiKeyAuth = RequestAuth.FromApiKey("api-key", "fake-api-key");

    [Fact]
    public async Task RateLimitRetriesWithANewRequestAndReappliesAuth()
    {
        var requestsCreated = 0;
        var calls = 0;
        var seenHeaders = new List<string?>();
        var factory = new TestHttpClientFactory((request, _) =>
        {
            calls++;
            seenHeaders.Add(request.Headers.Authorization?.ToString());
            if (calls == 1)
            {
                var limited = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                limited.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.Zero);
                return Task.FromResult(limited);
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });
        var tokens = new FakeEntraTokenProvider("entra-token-1");
        var api = new ApiHttp(factory, tokens);

        using var response = await api.SendAsync(() =>
        {
            requestsCreated++;
            return new HttpRequestMessage(HttpMethod.Post, "https://example.com");
        }, RequestAuth.FromEntra(EntraScopes.CognitiveServices), "test service", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, calls);
        Assert.Equal(2, requestsCreated);
        Assert.Equal(["Bearer entra-token-1", "Bearer entra-token-1"], seenHeaders);
        Assert.Equal([EntraScopes.CognitiveServices, EntraScopes.CognitiveServices], tokens.RequestedScopes);
    }

    [Fact]
    public async Task UnauthorizedResponseIsNotRetriedOrExposed()
    {
        var calls = 0;
        var factory = new TestHttpClientFactory((_, _) =>
        {
            calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                Content = new StringContent("fake-secret-from-upstream")
            });
        });
        var api = new ApiHttp(factory, new FakeEntraTokenProvider("unused"));

        var error = await Assert.ThrowsAsync<McpException>(() => api.SendAsync(
            () => new HttpRequestMessage(HttpMethod.Post, "https://example.com"),
            DefaultApiKeyAuth, "test service", TestContext.Current.CancellationToken));

        Assert.Equal(1, calls);
        Assert.Contains("401", error.Message);
        Assert.Contains("API key", error.Message);
        Assert.DoesNotContain("fake-secret-from-upstream", error.Message);
        Assert.DoesNotContain("fake-api-key", error.Message);
    }

    [Fact]
    public async Task UnauthorizedEntraResponseInvalidatesTokenCacheWithoutRetryingOrLeakingToken()
    {
        var calls = 0;
        var factory = new TestHttpClientFactory((_, _) =>
        {
            calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                Content = new StringContent("upstream-entra-error-body")
            });
        });
        var tokens = new FakeEntraTokenProvider("secret-bearer-token-999");
        var api = new ApiHttp(factory, tokens);

        var error = await Assert.ThrowsAsync<McpException>(() => api.SendAsync(
            () => new HttpRequestMessage(HttpMethod.Post, "https://example.cognitiveservices.azure.com"),
            RequestAuth.FromEntra(EntraScopes.CognitiveServices),
            "test service",
            TestContext.Current.CancellationToken));

        Assert.Equal(1, calls);
        Assert.Contains("401", error.Message);
        Assert.Contains("Microsoft Entra ID", error.Message);
        Assert.DoesNotContain("upstream-entra-error-body", error.Message);
        Assert.DoesNotContain("secret-bearer-token-999", error.Message);
        Assert.Equal([(EntraScopes.CognitiveServices, "secret-bearer-token-999")], tokens.Invalidations);
    }

    [Fact]
    public async Task EntraAuthSupportsOptionalBearerPrefixForSpeechTts()
    {
        string? authorization = null;
        var api = new ApiHttp(new TestHttpClientFactory((request, _) =>
        {
            authorization = request.Headers.Authorization?.ToString();
            Assert.False(request.Headers.Contains("Ocp-Apim-Subscription-Key"));
            Assert.False(request.Headers.Contains("api-key"));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }), new FakeEntraTokenProvider("fake-token"));

        const string prefix = "aad#/subscriptions/sub/resourceGroups/rg/providers/Microsoft.CognitiveServices/accounts/acc#";
        using var response = await api.SendAsync(
            () => new HttpRequestMessage(HttpMethod.Post, "https://example.cognitiveservices.azure.com/tts/cognitiveservices/v1"),
            RequestAuth.FromEntra(EntraScopes.CognitiveServices, prefix),
            "Azure Speech TTS",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal($"Bearer {prefix}fake-token", authorization);
    }

    [Fact]
    public void RetryAfterIsClampedForPastAndDistantDates()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.Equal(TimeSpan.Zero, ApiHttp.RetryDelay(new RetryConditionHeaderValue(now.AddSeconds(-1)), 1, now));
        Assert.Equal(TimeSpan.FromSeconds(60), ApiHttp.RetryDelay(new RetryConditionHeaderValue(now.AddMinutes(2)), 1, now));
        Assert.Equal(TimeSpan.FromSeconds(10), ApiHttp.RetryDelay(null, 1, now));
    }

    [Fact]
    public async Task RateLimitStopsAfterThreeAttempts()
    {
        var calls = 0;
        var api = new ApiHttp(new TestHttpClientFactory((_, _) =>
        {
            calls++;
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.Zero);
            return Task.FromResult(response);
        }), new FakeEntraTokenProvider("unused"));

        var error = await Assert.ThrowsAsync<McpException>(() => api.SendAsync(
            () => new HttpRequestMessage(HttpMethod.Post, "https://example.com"),
            DefaultApiKeyAuth, "test service", TestContext.Current.CancellationToken));

        Assert.Equal(3, calls);
        Assert.Contains("429", error.Message);
    }

    [Fact]
    public async Task CancellationInterruptsRetryDelay()
    {
        var calls = 0;
        var api = new ApiHttp(new TestHttpClientFactory((_, _) =>
        {
            calls++;
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(60));
            return Task.FromResult(response);
        }), new FakeEntraTokenProvider("unused"));
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => api.SendAsync(
            () => new HttpRequestMessage(HttpMethod.Post, "https://example.com"),
            DefaultApiKeyAuth, "test service", cancellation.Token));

        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task NetworkFailuresAreNotRetriedOrExposed()
    {
        var calls = 0;
        var api = new ApiHttp(new TestHttpClientFactory((_, _) =>
        {
            calls++;
            return Task.FromException<HttpResponseMessage>(new HttpRequestException("private network detail"));
        }), new FakeEntraTokenProvider("unused"));

        var error = await Assert.ThrowsAsync<McpException>(() => api.SendAsync(
            () => new HttpRequestMessage(HttpMethod.Post, "https://example.com"),
            DefaultApiKeyAuth, "test service", TestContext.Current.CancellationToken));

        Assert.Equal(1, calls);
        Assert.DoesNotContain("private network detail", error.Message);
    }

    [Fact]
    public void RedirectHelperStripsSensitiveHeadersAcrossOriginsAndRejectsUnsafeDowngrades()
    {
        var origin = new Uri("https://example.services.ai.azure.com/api/download");
        using var source = new HttpRequestMessage(HttpMethod.Get, origin);
        source.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "secret-token");
        source.Headers.Add("api-key", "secret-key");
        source.Headers.Add("Ocp-Apim-Subscription-Key", "secret-speech-key");
        source.Headers.Add("X-Custom-Header", "keep-me");

        using var sameOrigin = ApiHttp.CreateRedirectRequest(
            HttpMethod.Get, origin, new Uri("/api/download-v2", UriKind.Relative), source.Headers);
        Assert.Equal("https://example.services.ai.azure.com/api/download-v2", sameOrigin.RequestUri!.AbsoluteUri);
        Assert.Equal("Bearer secret-token", sameOrigin.Headers.Authorization?.ToString());
        Assert.True(sameOrigin.Headers.Contains("api-key"));
        Assert.True(sameOrigin.Headers.Contains("X-Custom-Header"));

        using var crossHost = ApiHttp.CreateRedirectRequest(
            HttpMethod.Get, origin, new Uri("https://storage.blob.core.windows.net/media/out.mp4"), source.Headers);
        Assert.Null(crossHost.Headers.Authorization);
        Assert.False(crossHost.Headers.Contains("api-key"));
        Assert.False(crossHost.Headers.Contains("Ocp-Apim-Subscription-Key"));
        Assert.True(crossHost.Headers.Contains("X-Custom-Header"));

        using var differentPort = ApiHttp.CreateRedirectRequest(
            HttpMethod.Get, origin, new Uri("https://example.services.ai.azure.com:8443/api/download"), source.Headers);
        Assert.Null(differentPort.Headers.Authorization);
        Assert.False(differentPort.Headers.Contains("api-key"));
        Assert.False(differentPort.Headers.Contains("Ocp-Apim-Subscription-Key"));

        Assert.Throws<McpException>(() => ApiHttp.CreateRedirectRequest(
            HttpMethod.Get, origin, new Uri("http://example.services.ai.azure.com/downgrade"), source.Headers));
        Assert.Throws<McpException>(() => ApiHttp.CreateRedirectRequest(
            HttpMethod.Get, origin, new Uri("http://127.0.0.1/downgrade"), source.Headers));
        Assert.Throws<McpException>(() => ApiHttp.CreateRedirectRequest(
            HttpMethod.Get, origin, new Uri("https://user:pass@other.example/file"), source.Headers));
    }

    private sealed class FakeEntraTokenProvider(string token) : IEntraTokenProvider
    {
        public List<string> RequestedScopes { get; } = [];
        public List<(string Scope, string? Token)> Invalidations { get; } = [];

        public ValueTask<string> GetTokenAsync(string scope, CancellationToken cancellationToken)
        {
            RequestedScopes.Add(scope);
            return ValueTask.FromResult(token);
        }

        public void Invalidate(string scope, string? failedToken = null) =>
            Invalidations.Add((scope, failedToken));
    }

    private sealed class TestHttpClientFactory(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new TestHandler(send));
    }

    private sealed class TestHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }
}
