using System.Reflection;
using System.Text;
using dotenv.net;
using ModelContextProtocol;

namespace FoundryMediaMcp;

internal enum FoundryAuthMode
{
    ApiKey,
    Entra
}

/// <param name="Target">File that init writes.</param>
/// <param name="ImportFrom">Earlier settings file whose values init offers when the target does not exist.</param>
/// <param name="CreateDirectory">Whether init may create the target's directory.</param>
/// <param name="HomeDirectory">Home directory that holds the default media folders. No defaults are offered without it.</param>
internal sealed record InitPaths(
    string Target, string? ImportFrom = null, bool CreateDirectory = false, string? HomeDirectory = null);

internal sealed class FoundrySettings
{
    public string? AuthMode { get; set; }
    public string? AzureTenantId { get; set; }
    public string? FoundryEndpoint { get; set; }
    public string? FoundryApiKey { get; set; }
    public string ImageDeployment { get; set; } = "MAI-Image-2.7";
    public string? VideoEndpoint { get; set; }
    public string? VideoKey { get; set; }
    public IReadOnlyDictionary<VideoModel, string> VideoDeployments { get; set; } = new Dictionary<VideoModel, string>();
    public string? SpeechEndpoint { get; set; }
    public string? SpeechRegion { get; set; }
    public string? SpeechKey { get; set; }
    public string? SpeechResourceId { get; set; }
    public string? OutputDir { get; set; }
    public string? InputDir { get; set; }
    internal string HomeDirectory { get; init; } = GetHomeDirectory();

    internal const string EnvFileVariable = "FOUNDRY_MEDIA_ENV_FILE";
    private static readonly string[] HomeExpressions =
        ["~", "$HOME", "${HOME}", "%USERPROFILE%", "$env:USERPROFILE", "$env:HOME"];
    private const string ProjectDirectoryMetadata = "FoundryMediaMcp.ProjectDirectory";
    private const string InitHint =
        "Run init in a terminal, for example with 'npx -y foundry-media init', and then restart the MCP server.";

    public static FoundrySettings FromEnvironment()
    {
        var overridePath = Environment.GetEnvironmentVariable(EnvFileVariable);
        var envFile = FindEnvFile(overridePath);
        if (envFile is null && !string.IsNullOrWhiteSpace(overridePath))
        {
            Console.Error.WriteLine($"warning: {EnvFileVariable} points to a missing file; no .env values were loaded.");
        }

        return FromSources(Environment.GetEnvironmentVariable, ReadEnvFile(envFile));
    }

    internal static FoundrySettings FromSources(
        Func<string, string?> environment,
        IReadOnlyDictionary<string, string> envFile)
    {
        string? Get(string name) =>
            Clean(environment(name)) ?? (envFile.TryGetValue(name, out var value) ? Clean(value) : null);

        return new()
        {
            AuthMode = Get("FOUNDRY_AUTH_MODE"),
            AzureTenantId = Get("AZURE_TENANT_ID"),
            FoundryEndpoint = Get("FOUNDRY_ENDPOINT"),
            FoundryApiKey = Get("FOUNDRY_API_KEY"),
            ImageDeployment = Get("MAI_IMAGE_DEPLOYMENT") ?? "MAI-Image-2.7",
            VideoEndpoint = Get("VIDEO_ENDPOINT"),
            VideoKey = Get("VIDEO_KEY"),
            VideoDeployments = VideoModelSpec.All
                .Select(spec => (spec.Model, Name: Get(spec.DeploymentVariable)))
                .Where(item => item.Name is not null)
                .ToDictionary(item => item.Model, item => item.Name!),
            SpeechEndpoint = Get("SPEECH_ENDPOINT"),
            SpeechRegion = Get("SPEECH_REGION"),
            SpeechKey = Get("SPEECH_KEY"),
            SpeechResourceId = Get("SPEECH_RESOURCE_ID"),
            OutputDir = Get("FOUNDRY_MEDIA_OUTPUT_DIR"),
            InputDir = Get("FOUNDRY_MEDIA_INPUT_DIR")
        };
    }

    internal static string? FindEnvFile(string? overridePath) =>
        FindEnvFile(overridePath, GetHomeDirectory(), AppContext.BaseDirectory, GetProjectDirectory());

    internal static string? FindEnvFile(
        string? overridePath, string homeDirectory, string baseDirectory, string? projectDirectory) =>
        GetEnvFileCandidates(overridePath, homeDirectory, baseDirectory, projectDirectory).FirstOrDefault(File.Exists);

    internal static InitPaths GetInitPaths(string? overridePath) =>
        GetInitPaths(overridePath, GetHomeDirectory(), AppContext.BaseDirectory, GetProjectDirectory());

    internal static InitPaths GetInitPaths(
        string? overridePath, string homeDirectory, string baseDirectory, string? projectDirectory)
    {
        var candidates = GetEnvFileCandidates(overridePath, homeDirectory, baseDirectory, projectDirectory);
        if (!string.IsNullOrWhiteSpace(overridePath))
        {
            return new InitPaths(candidates[0], HomeDirectory: homeDirectory);
        }

        // Earlier versions kept .env next to the executable, which was installed in ~/foundry-media-mcp.
        var earlier = candidates.Skip(1)
            .Append(Path.Combine(homeDirectory, "foundry-media-mcp", ".env"))
            .FirstOrDefault(File.Exists);
        return new InitPaths(candidates[0], earlier, CreateDirectory: true, homeDirectory);
    }

    private static string? GetProjectDirectory() =>
        typeof(FoundrySettings).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == ProjectDirectoryMetadata)?.Value;

    private static List<string> GetEnvFileCandidates(
        string? overridePath, string homeDirectory, string baseDirectory, string? projectDirectory)
    {
        if (!string.IsNullOrWhiteSpace(overridePath))
        {
            if (!Path.IsPathFullyQualified(overridePath))
            {
                throw new InvalidOperationException($"{EnvFileVariable} must be an absolute file path.");
            }

            return [overridePath];
        }

        var paths = new List<string>();
        if (!string.IsNullOrWhiteSpace(homeDirectory))
        {
            paths.Add(Path.Combine(homeDirectory, ".foundry-media", ".env"));
        }

        paths.Add(Path.Combine(baseDirectory, ".env"));
        if (!string.IsNullOrWhiteSpace(projectDirectory))
        {
            paths.Add(Path.Combine(projectDirectory, ".env"));
        }

        return paths;
    }

    internal static IReadOnlyDictionary<string, string> ReadEnvFile(string? path)
    {
        if (path is null)
        {
            return new Dictionary<string, string>();
        }

        try
        {
            return ParseEnvText(File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The parser's message can quote file content, so only the path is reported.
            throw new InvalidOperationException($"Failed to read the .env file at {path}.");
        }
    }

    internal static IReadOnlyDictionary<string, string> ParseEnvText(string text)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        try
        {
            return new Dictionary<string, string>(DotEnv.Fluent()
                .WithExceptions()
                .WithEnvStreams(stream)
                .WithTrimValues()
                .WithoutVariableExpansion()
                .Read(), StringComparer.Ordinal);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            throw new InvalidOperationException("Failed to parse the .env content.");
        }
    }

    public FoundryAuthMode GetAuthMode()
    {
        if (string.IsNullOrWhiteSpace(AuthMode))
        {
            return FoundryAuthMode.ApiKey;
        }

        if (AuthMode.Equals("apikey", StringComparison.OrdinalIgnoreCase))
        {
            return FoundryAuthMode.ApiKey;
        }

        if (AuthMode.Equals("entra", StringComparison.OrdinalIgnoreCase))
        {
            return FoundryAuthMode.Entra;
        }

        throw new McpException("FOUNDRY_AUTH_MODE must be 'apikey' or 'entra'.");
    }

    public string? GetAzureTenantId()
    {
        if (string.IsNullOrWhiteSpace(AzureTenantId))
        {
            return null;
        }

        if (AzureTenantId.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '-' and not '.'))
        {
            throw new McpException("AZURE_TENANT_ID must be a valid Microsoft Entra tenant ID or domain.");
        }

        return AzureTenantId;
    }

    public string? GetSpeechResourceId()
    {
        if (string.IsNullOrWhiteSpace(SpeechResourceId))
        {
            return null;
        }

        if (SpeechResourceId.Any(c => char.IsControl(c) || char.IsWhiteSpace(c) || c is '#' or '?')
            || !SpeechResourceId.StartsWith('/'))
        {
            throw new McpException(
                "SPEECH_RESOURCE_ID must be an Azure Cognitive Services account resource ID (/subscriptions/<id>/resourceGroups/<rg>/providers/Microsoft.CognitiveServices/accounts/<name>).");
        }

        var segments = SpeechResourceId.Split('/');
        if (segments.Length != 9
            || segments[0].Length != 0
            || !segments[1].Equals("subscriptions", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrEmpty(segments[2])
            || !segments[3].Equals("resourceGroups", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrEmpty(segments[4])
            || !segments[5].Equals("providers", StringComparison.OrdinalIgnoreCase)
            || !segments[6].Equals("Microsoft.CognitiveServices", StringComparison.OrdinalIgnoreCase)
            || !segments[7].Equals("accounts", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrEmpty(segments[8]))
        {
            throw new McpException(
                "SPEECH_RESOURCE_ID must be an Azure Cognitive Services account resource ID (/subscriptions/<id>/resourceGroups/<rg>/providers/Microsoft.CognitiveServices/accounts/<name>).");
        }

        return SpeechResourceId;
    }

    public (Uri Endpoint, RequestAuth Auth) RequireImage()
    {
        var mode = GetAuthMode();
        var endpoint = RequireEndpoint(FoundryEndpoint, "FOUNDRY_ENDPOINT");
        if (string.IsNullOrWhiteSpace(ImageDeployment))
        {
            throw new McpException("MAI_IMAGE_DEPLOYMENT must not be empty.");
        }

        if (mode == FoundryAuthMode.Entra)
        {
            return (endpoint, RequestAuth.FromEntra(EntraScopes.CognitiveServices));
        }

        var key = RequireKey(FoundryApiKey, "FOUNDRY_API_KEY");
        return (endpoint, RequestAuth.FromApiKey("api-key", key));
    }

    public (Uri Endpoint, RequestAuth Auth) RequireVideo()
    {
        var mode = GetAuthMode();
        var hasOwnEndpoint = !string.IsNullOrWhiteSpace(VideoEndpoint);
        var endpoint = hasOwnEndpoint
            ? RequireEndpoint(VideoEndpoint, "VIDEO_ENDPOINT")
            : RequireEndpoint(FoundryEndpoint, "VIDEO_ENDPOINT or FOUNDRY_ENDPOINT");
        if (mode == FoundryAuthMode.Entra)
        {
            return (endpoint, RequestAuth.FromEntra(EntraScopes.CognitiveServices));
        }

        // A separate endpoint is usually another resource, so its requests must not carry FOUNDRY_API_KEY.
        var key = hasOwnEndpoint
            ? RequireKey(VideoKey, "VIDEO_KEY (required with VIDEO_ENDPOINT)")
            : RequireKey(VideoKey ?? FoundryApiKey, "VIDEO_KEY or FOUNDRY_API_KEY");
        return (endpoint, RequestAuth.FromApiKey("api-key", key));
    }

    public (Uri Endpoint, RequestAuth Auth) RequireTts()
    {
        var mode = GetAuthMode();
        if (mode == FoundryAuthMode.Entra)
        {
            var customEndpoint = RequireSpeechCustomSubdomainEndpoint();
            var resourceId = GetSpeechResourceId();
            var prefix = resourceId is null ? null : $"aad#{resourceId}#";
            return (new Uri(customEndpoint, "tts/"), RequestAuth.FromEntra(EntraScopes.CognitiveServices, prefix));
        }

        var key = RequireSpeechKey();
        var endpoint = SpeechEndpoint is not null
            ? new Uri(RequireEndpoint(SpeechEndpoint, "SPEECH_ENDPOINT"), "tts/")
            : RegionEndpoint("tts");
        return (endpoint, RequestAuth.FromApiKey("Ocp-Apim-Subscription-Key", key));
    }

    public (Uri Endpoint, RequestAuth Auth) RequireStt()
    {
        var mode = GetAuthMode();
        if (mode == FoundryAuthMode.Entra)
        {
            var customEndpoint = RequireSpeechCustomSubdomainEndpoint();
            return (customEndpoint, RequestAuth.FromEntra(EntraScopes.CognitiveServices));
        }

        var key = RequireSpeechKey();
        var endpoint = SpeechEndpoint is not null
            ? RequireEndpoint(SpeechEndpoint, "SPEECH_ENDPOINT")
            : RegionEndpoint("api.cognitive");
        return (endpoint, RequestAuth.FromApiKey("Ocp-Apim-Subscription-Key", key));
    }

    public string RequireOutputDirectory()
    {
        var output = OutputDir
            ?? GetDefaultFolder("FOUNDRY_MEDIA_OUTPUT_DIR", HomeDirectory)
            ?? throw new McpException("Set FOUNDRY_MEDIA_OUTPUT_DIR to an absolute directory path.");
        return RequireAbsolutePath(output, "FOUNDRY_MEDIA_OUTPUT_DIR", HomeDirectory);
    }

    public string? GetInputDirectory()
    {
        if (InputDir is not null)
        {
            return RequireAbsolutePath(InputDir, "FOUNDRY_MEDIA_INPUT_DIR", HomeDirectory);
        }

        // Nobody asked for the default folder, so a missing one is not an error. It just holds no input files.
        var folder = GetDefaultFolder("FOUNDRY_MEDIA_INPUT_DIR", HomeDirectory);
        return Directory.Exists(folder) ? folder : null;
    }

    internal static string? GetDefaultFolder(string name, string? home) => name switch
    {
        _ when string.IsNullOrWhiteSpace(home) => null,
        "FOUNDRY_MEDIA_OUTPUT_DIR" => Path.Combine(home, "foundry-media", "output"),
        "FOUNDRY_MEDIA_INPUT_DIR" => Path.Combine(home, "foundry-media", "input"),
        _ => null
    };

    internal static string GetHomeDirectory() => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// <summary>Replaces a leading home directory expression, whichever shell or OS it comes from.</summary>
    internal static string ExpandHome(string value, string home)
    {
        foreach (var expression in HomeExpressions)
        {
            if (value.StartsWith(expression, StringComparison.OrdinalIgnoreCase) && home.Length > 0)
            {
                var rest = value[expression.Length..];
                if (rest.Length == 0)
                {
                    return home;
                }

                if (rest[0] == Path.DirectorySeparatorChar || rest[0] == Path.AltDirectorySeparatorChar)
                {
                    return Path.Join(home, rest);
                }
            }
        }

        return value;
    }

    private string RequireSpeechKey() =>
        RequireKey(SpeechKey ?? FoundryApiKey, "SPEECH_KEY or FOUNDRY_API_KEY");

    private Uri RequireSpeechCustomSubdomainEndpoint()
    {
        if (string.IsNullOrWhiteSpace(SpeechEndpoint))
        {
            if (!string.IsNullOrWhiteSpace(SpeechRegion))
            {
                throw new McpException(
                    "SPEECH_ENDPOINT must be set to a custom subdomain endpoint (such as https://<resource>.cognitiveservices.azure.com) when FOUNDRY_AUTH_MODE=entra; SPEECH_REGION alone is not supported with Microsoft Entra ID.");
            }

            throw new McpException(
                "SPEECH_ENDPOINT must be set to a custom subdomain endpoint (such as https://<resource>.cognitiveservices.azure.com) when FOUNDRY_AUTH_MODE=entra.");
        }

        var endpoint = RequireEndpoint(SpeechEndpoint, "SPEECH_ENDPOINT");
        if (!endpoint.IsLoopback && IsRegionalSpeechHost(endpoint.Host))
        {
            throw new McpException(
                "SPEECH_ENDPOINT must be a custom subdomain endpoint (such as https://<resource>.cognitiveservices.azure.com) when FOUNDRY_AUTH_MODE=entra; regional Speech endpoints are not supported.");
        }

        return endpoint;
    }

    private static bool IsRegionalSpeechHost(string host) =>
        host.EndsWith(".api.cognitive.microsoft.com", StringComparison.OrdinalIgnoreCase)
        || host.EndsWith(".tts.speech.microsoft.com", StringComparison.OrdinalIgnoreCase)
        || host.EndsWith(".stt.speech.microsoft.com", StringComparison.OrdinalIgnoreCase)
        || host.EndsWith(".voice.speech.microsoft.com", StringComparison.OrdinalIgnoreCase)
        || host.EndsWith(".api.cognitive.microsoft.us", StringComparison.OrdinalIgnoreCase)
        || host.EndsWith(".tts.speech.azure.us", StringComparison.OrdinalIgnoreCase)
        || host.EndsWith(".stt.speech.azure.us", StringComparison.OrdinalIgnoreCase)
        || host.EndsWith(".api.cognitive.azure.cn", StringComparison.OrdinalIgnoreCase)
        || host.EndsWith(".tts.speech.azure.cn", StringComparison.OrdinalIgnoreCase)
        || host.EndsWith(".stt.speech.azure.cn", StringComparison.OrdinalIgnoreCase);

    private static string RequireKey(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new McpException($"{name} is not set. {InitHint}");
        }

        if (value.Any(char.IsControl))
        {
            throw new McpException($"{name} contains invalid characters.");
        }

        return value;
    }

    private Uri RegionEndpoint(string service)
    {
        var region = SpeechRegion;
        if (string.IsNullOrWhiteSpace(region))
        {
            throw new McpException($"Set SPEECH_ENDPOINT or SPEECH_REGION. {InitHint}");
        }

        if (region.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-'))
        {
            throw new McpException("SPEECH_REGION must be an Azure region name.");
        }

        var host = service == "tts"
            ? $"{region}.tts.speech.microsoft.com"
            : $"{region}.api.cognitive.microsoft.com";
        return new Uri($"https://{host}/");
    }

    private static Uri RequireEndpoint(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new McpException($"{name} is not set. {InitHint}");
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out var endpoint)
            || !string.IsNullOrEmpty(endpoint.UserInfo)
            || !string.IsNullOrEmpty(endpoint.Query)
            || !string.IsNullOrEmpty(endpoint.Fragment)
            || (endpoint.Scheme != Uri.UriSchemeHttps
                && !(endpoint.Scheme == Uri.UriSchemeHttp && endpoint.IsLoopback)))
        {
            throw new McpException($"{name} must be an HTTPS endpoint without credentials, query, or fragment.");
        }

        var builder = new UriBuilder(endpoint) { Path = endpoint.AbsolutePath.TrimEnd('/') + "/" };
        return builder.Uri;
    }

    internal static string RequireAbsolutePath(string value, string name, string home)
    {
        value = ExpandHome(value, home);
        if (string.IsNullOrWhiteSpace(value) || !Path.IsPathFullyQualified(value))
        {
            throw new McpException($"{name} must be an absolute directory path or start with ~.");
        }

        try
        {
            return Path.GetFullPath(value);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new McpException($"{name} must be a valid absolute directory path.");
        }
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
