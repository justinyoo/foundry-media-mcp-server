using System.Collections.Concurrent;

using Azure.Core;
using Azure.Identity;

using ModelContextProtocol;

namespace FoundryMediaMcp;

internal static class EntraScopes
{
    public const string CognitiveServices = "https://cognitiveservices.azure.com/.default";
}

internal readonly record struct RequestAuth(
    string HeaderName,
    string? ApiKey,
    string? EntraScope,
    string? BearerPrefix = null)
{
    public bool IsEntra => EntraScope is not null;

    public static RequestAuth FromApiKey(string headerName, string apiKey) =>
        new(headerName, apiKey, null);

    public static RequestAuth FromEntra(string scope, string? bearerPrefix = null) =>
        new("Authorization", null, scope, bearerPrefix);
}

internal interface IEntraTokenProvider
{
    ValueTask<string> GetTokenAsync(string scope, CancellationToken cancellationToken);
    void Invalidate(string scope, string? failedToken = null);
}

internal sealed class AzureEntraTokenProvider : IEntraTokenProvider, IDisposable
{
    private static readonly TimeSpan RefreshBuffer = TimeSpan.FromMinutes(5);
    private readonly Lazy<TokenCredential> _credential;
    private readonly Func<DateTimeOffset> _clock;
    private readonly ConcurrentDictionary<string, ScopeCache> _caches = new(StringComparer.Ordinal);

    public AzureEntraTokenProvider(FoundrySettings settings)
        : this(() => CreateDefaultCredential(settings), () => DateTimeOffset.UtcNow)
    {
    }

    internal AzureEntraTokenProvider(TokenCredential credential, Func<DateTimeOffset>? clock = null)
        : this(() => credential, clock ?? (() => DateTimeOffset.UtcNow))
    {
    }

    private AzureEntraTokenProvider(Func<TokenCredential> credentialFactory, Func<DateTimeOffset> clock)
    {
        _credential = new Lazy<TokenCredential>(credentialFactory, LazyThreadSafetyMode.ExecutionAndPublication);
        _clock = clock;
    }

    public async ValueTask<string> GetTokenAsync(string scope, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(scope) || scope.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)))
        {
            throw new McpException("Microsoft Entra ID token scope is invalid.");
        }

        var entry = _caches.GetOrAdd(scope, static _ => new ScopeCache());
        if (entry.TryGetValidToken(_clock(), RefreshBuffer, out var cached))
        {
            return cached;
        }

        await entry.Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (entry.TryGetValidToken(_clock(), RefreshBuffer, out cached))
            {
                return cached;
            }

            AccessToken token;
            try
            {
                var credential = _credential.Value;
                token = await credential.GetTokenAsync(new TokenRequestContext([scope]), cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex) when (ex is AuthenticationFailedException or CredentialUnavailableException
                or InvalidOperationException or ArgumentException)
            {
                // Never propagate raw Azure.Identity or CLI stderr details into MCP errors.
                throw new McpException(
                    "Microsoft Entra ID authentication failed. Run 'az login' or 'azd auth login', or set AZURE_TENANT_ID, AZURE_CLIENT_ID, and AZURE_CLIENT_SECRET.");
            }

            if (string.IsNullOrWhiteSpace(token.Token)
                || token.Token.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)))
            {
                throw new McpException("Microsoft Entra ID returned an invalid access token.");
            }

            entry.Set(token);
            return token.Token;
        }
        finally
        {
            entry.Gate.Release();
        }
    }

    public void Invalidate(string scope, string? failedToken = null)
    {
        if (_caches.TryGetValue(scope, out var entry))
        {
            entry.Clear(failedToken);
        }
    }

    public void Dispose()
    {
        foreach (var entry in _caches.Values)
        {
            entry.Gate.Dispose();
        }
    }

    internal static TokenCredential CreateDefaultCredential(FoundrySettings settings)
    {
        var tenantId = settings.GetAzureTenantId();
        // EnvironmentCredential sends its own HTTPS requests if a client ID is set. The others run a separate command.
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AZURE_CLIENT_ID")))
        {
            OpenSsl.EnsureAvailable();
        }

        return new ChainedTokenCredential(
            new EnvironmentCredential(),
            new AzureCliCredential(new AzureCliCredentialOptions { TenantId = tenantId }),
            new AzureDeveloperCliCredential(new AzureDeveloperCliCredentialOptions { TenantId = tenantId }));
    }

    private sealed class ScopeCache
    {
        private readonly Lock _sync = new();
        private AccessToken? _token;

        public SemaphoreSlim Gate { get; } = new(1, 1);

        public bool TryGetValidToken(DateTimeOffset now, TimeSpan refreshBuffer, out string token)
        {
            lock (_sync)
            {
                if (_token is { } current
                    && !string.IsNullOrEmpty(current.Token)
                    && current.ExpiresOn > now + refreshBuffer)
                {
                    token = current.Token;
                    return true;
                }
            }

            token = "";
            return false;
        }

        public void Set(AccessToken token)
        {
            lock (_sync)
            {
                _token = token;
            }
        }

        public void Clear(string? expectedToken)
        {
            lock (_sync)
            {
                if (expectedToken is null || string.Equals(_token?.Token, expectedToken, StringComparison.Ordinal))
                {
                    _token = null;
                }
            }
        }
    }
}
