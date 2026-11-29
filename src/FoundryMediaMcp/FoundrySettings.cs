using System.Reflection;
using dotenv.net;
using ModelContextProtocol;

namespace FoundryMediaMcp;

internal sealed class FoundrySettings
{
    public string? FoundryEndpoint { get; set; }
    public string? FoundryApiKey { get; set; }
    public string ImageDeployment { get; set; } = "MAI-Image-2.7";
    public string? SpeechEndpoint { get; set; }
    public string? SpeechRegion { get; set; }
    public string? SpeechKey { get; set; }
    public string? OutputDir { get; set; }
    public string? InputRoot { get; set; }

    internal const string EnvFileVariable = "FOUNDRY_MEDIA_MCP_ENV_FILE";
    private const string ProjectDirectoryMetadata = "FoundryMediaMcp.ProjectDirectory";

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
            FoundryEndpoint = Get("FOUNDRY_ENDPOINT"),
            FoundryApiKey = Get("FOUNDRY_API_KEY"),
            ImageDeployment = Get("MAI_IMAGE_DEPLOYMENT") ?? "MAI-Image-2.7",
            SpeechEndpoint = Get("SPEECH_ENDPOINT"),
            SpeechRegion = Get("SPEECH_REGION"),
            SpeechKey = Get("SPEECH_KEY"),
            OutputDir = Get("OUTPUT_DIR"),
            InputRoot = Get("INPUT_ROOT")
        };
    }

    internal static string? FindEnvFile(string? overridePath)
    {
        if (!string.IsNullOrWhiteSpace(overridePath))
        {
            if (!Path.IsPathFullyQualified(overridePath))
            {
                throw new InvalidOperationException($"{EnvFileVariable} must be an absolute file path.");
            }

            return File.Exists(overridePath) ? overridePath : null;
        }

        var directories = new List<string> { AppContext.BaseDirectory };
        var projectDirectory = typeof(FoundrySettings).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == ProjectDirectoryMetadata)?.Value;
        if (!string.IsNullOrWhiteSpace(projectDirectory))
        {
            directories.Add(projectDirectory);
        }

        return directories
            .Select(directory => Path.Combine(directory, ".env"))
            .FirstOrDefault(File.Exists);
    }

    internal static IReadOnlyDictionary<string, string> ReadEnvFile(string? path)
    {
        if (path is null)
        {
            return new Dictionary<string, string>();
        }

        try
        {
            return new Dictionary<string, string>(DotEnv.Fluent()
                .WithExceptions()
                .WithEnvFiles(path)
                .WithTrimValues()
                .WithoutVariableExpansion()
                .Read(), StringComparer.Ordinal);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The parser's message can quote file content, so only the path is reported.
            throw new InvalidOperationException($"Failed to read the .env file at {path}.");
        }
    }

    public (Uri Endpoint, string Key) RequireImage()
    {
        var endpoint = RequireEndpoint(FoundryEndpoint, "FOUNDRY_ENDPOINT");
        var key = RequireKey(FoundryApiKey, "FOUNDRY_API_KEY");
        if (string.IsNullOrWhiteSpace(ImageDeployment))
        {
            throw new McpException("MAI_IMAGE_DEPLOYMENT must not be empty.");
        }

        return (endpoint, key);
    }

    public (Uri Endpoint, string Key) RequireTts()
    {
        var key = RequireSpeechKey();
        var endpoint = SpeechEndpoint is not null
            ? new Uri(RequireEndpoint(SpeechEndpoint, "SPEECH_ENDPOINT"), "tts/")
            : RegionEndpoint("tts");
        return (endpoint, key);
    }

    public (Uri Endpoint, string Key) RequireStt()
    {
        var key = RequireSpeechKey();
        var endpoint = SpeechEndpoint is not null
            ? RequireEndpoint(SpeechEndpoint, "SPEECH_ENDPOINT")
            : RegionEndpoint("api.cognitive");
        return (endpoint, key);
    }

    public string RequireOutputDirectory()
    {
        var output = OutputDir;
        if (output is null)
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (string.IsNullOrWhiteSpace(home))
            {
                throw new McpException("Set OUTPUT_DIR to an absolute directory path.");
            }

            output = Path.Combine(home, "foundry-media-mcp-output");
        }

        return RequireAbsolutePath(output, "OUTPUT_DIR");
    }

    public string? GetInputRoot() =>
        InputRoot is null ? null : RequireAbsolutePath(InputRoot, "INPUT_ROOT");

    private string RequireSpeechKey() =>
        RequireKey(SpeechKey ?? FoundryApiKey, "SPEECH_KEY or FOUNDRY_API_KEY");

    private static string RequireKey(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new McpException($"{name} is not set.");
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
            throw new McpException("Set SPEECH_ENDPOINT or SPEECH_REGION.");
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
            throw new McpException($"{name} is not set.");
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

    private static string RequireAbsolutePath(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value) || !Path.IsPathFullyQualified(value))
        {
            throw new McpException($"{name} must be an absolute directory path.");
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
