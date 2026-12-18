using Azure.Core;
using Azure.Identity;

using ModelContextProtocol;

namespace FoundryMediaMcp.Tests;

public sealed class EntraTokenProviderTests
{
    [Fact]
    public async Task CachesTokensPerScopeIndependentlyAndRefreshesBeforeExpiry()
    {
        var now = new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
        var requests = new List<string>();
        var credential = new FakeTokenCredential((context, _) =>
        {
            var scope = Assert.Single(context.Scopes);
            requests.Add(scope);
            return new AccessToken($"token-{requests.Count}-{scope.GetHashCode():X}", now.AddMinutes(30));
        });
        using var provider = new AzureEntraTokenProvider(credential, () => now);
        var cancellation = TestContext.Current.CancellationToken;

        var firstCog = await provider.GetTokenAsync(EntraScopes.CognitiveServices, cancellation);
        var cachedCog = await provider.GetTokenAsync(EntraScopes.CognitiveServices, cancellation);
        var otherScope = await provider.GetTokenAsync("https://ai.azure.com/.default", cancellation);

        Assert.Equal(firstCog, cachedCog);
        Assert.NotEqual(firstCog, otherScope);
        Assert.Equal([EntraScopes.CognitiveServices, "https://ai.azure.com/.default"], requests);

        // Advance within the 5-minute refresh buffer to force refresh for CognitiveServices only.
        now = now.AddMinutes(26);
        var refreshedCog = await provider.GetTokenAsync(EntraScopes.CognitiveServices, cancellation);
        Assert.NotEqual(firstCog, refreshedCog);
        Assert.Equal(3, requests.Count);
    }

    [Fact]
    public async Task InvalidateClearsOnlyMatchingTokenForThatScope()
    {
        var now = new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
        var count = 0;
        var credential = new FakeTokenCredential((_, _) =>
            new AccessToken($"token-{Interlocked.Increment(ref count)}", now.AddHours(1)));
        using var provider = new AzureEntraTokenProvider(credential, () => now);
        var cancellation = TestContext.Current.CancellationToken;

        var first = await provider.GetTokenAsync(EntraScopes.CognitiveServices, cancellation);
        provider.Invalidate(EntraScopes.CognitiveServices, "stale-different-token");
        Assert.Equal(first, await provider.GetTokenAsync(EntraScopes.CognitiveServices, cancellation));

        provider.Invalidate(EntraScopes.CognitiveServices, first);
        var second = await provider.GetTokenAsync(EntraScopes.CognitiveServices, cancellation);
        Assert.NotEqual(first, second);
        Assert.Equal(2, count);
    }

    [Fact]
    public async Task CredentialFailureIsSanitizedWithoutLeakingRawDetails()
    {
        var credential = new FakeTokenCredential((_, _) =>
            throw new AuthenticationFailedException("raw-cli-stderr-secret-token-xyz"));
        using var provider = new AzureEntraTokenProvider(credential);

        var error = await Assert.ThrowsAsync<McpException>(async () =>
            await provider.GetTokenAsync(EntraScopes.CognitiveServices, TestContext.Current.CancellationToken));

        Assert.Contains("az login", error.Message);
        Assert.DoesNotContain("raw-cli-stderr-secret-token-xyz", error.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("token with space")]
    [InlineData("token\r\nInjected: 1")]
    public async Task RejectsMalformedAccessTokens(string badToken)
    {
        var credential = new FakeTokenCredential((_, _) =>
            new AccessToken(badToken, DateTimeOffset.UtcNow.AddHours(1)));
        using var provider = new AzureEntraTokenProvider(credential);

        var error = await Assert.ThrowsAsync<McpException>(async () =>
            await provider.GetTokenAsync(EntraScopes.CognitiveServices, TestContext.Current.CancellationToken));

        Assert.Contains("invalid access token", error.Message);
    }

    private sealed class FakeTokenCredential(
        Func<TokenRequestContext, CancellationToken, AccessToken> getToken) : TokenCredential
    {
        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            getToken(requestContext, cancellationToken);

        public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            ValueTask.FromResult(getToken(requestContext, cancellationToken));
    }
}
