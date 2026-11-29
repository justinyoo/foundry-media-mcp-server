using System.Net;
using System.Net.Http.Headers;
using ModelContextProtocol;

namespace FoundryMediaMcp.Tests;

public sealed class ApiHttpTests
{
    [Fact]
    public async Task RateLimitRetriesWithANewRequest()
    {
        var requestsCreated = 0;
        var calls = 0;
        var factory = new TestHttpClientFactory((_, _) =>
        {
            calls++;
            if (calls == 1)
            {
                var limited = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                limited.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.Zero);
                return Task.FromResult(limited);
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });
        var api = new ApiHttp(factory);

        using var response = await api.SendAsync(() =>
        {
            requestsCreated++;
            return new HttpRequestMessage(HttpMethod.Post, "https://example.com");
        }, "test service", CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, calls);
        Assert.Equal(2, requestsCreated);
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
        var api = new ApiHttp(factory);

        var error = await Assert.ThrowsAsync<McpException>(() => api.SendAsync(
            () => new HttpRequestMessage(HttpMethod.Post, "https://example.com"),
            "test service", CancellationToken.None));

        Assert.Equal(1, calls);
        Assert.Contains("401", error.Message);
        Assert.DoesNotContain("fake-secret-from-upstream", error.Message);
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
        }));

        var error = await Assert.ThrowsAsync<McpException>(() => api.SendAsync(
            () => new HttpRequestMessage(HttpMethod.Post, "https://example.com"),
            "test service", CancellationToken.None));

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
        }));
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => api.SendAsync(
            () => new HttpRequestMessage(HttpMethod.Post, "https://example.com"),
            "test service", cancellation.Token));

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
        }));

        var error = await Assert.ThrowsAsync<McpException>(() => api.SendAsync(
            () => new HttpRequestMessage(HttpMethod.Post, "https://example.com"),
            "test service", CancellationToken.None));

        Assert.Equal(1, calls);
        Assert.DoesNotContain("private network detail", error.Message);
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
