using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;

namespace FoundryMediaMcp;

/// <summary>Non-secret settings that azd recorded for the project in the current directory.</summary>
internal sealed record AzdEnvironment(string Name, IReadOnlyDictionary<string, string> Values)
{
    public const string DisableLocalAuth = "DISABLE_LOCAL_AUTH";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);
    private static readonly string[] Endpoints = ["FOUNDRY_ENDPOINT", "VIDEO_ENDPOINT", "SPEECH_ENDPOINT"];

    // An azd environment can hold unrelated or secret values, so everything else is ignored.
    private static readonly string[] Names =
    [
        .. Endpoints, "AZURE_TENANT_ID", "MAI_IMAGE_DEPLOYMENT", "SPEECH_REGION", "SPEECH_RESOURCE_ID", DisableLocalAuth
    ];

    /// <summary>Returns null when azd is missing or the directory has no environment for this server.</summary>
    public static AzdEnvironment? Read() =>
        Read(Environment.GetEnvironmentVariable("PATH"), Environment.CurrentDirectory);

    internal static AzdEnvironment? Read(string? searchPath, string directory)
    {
        // Resolved from PATH only: on Windows, starting "azd" by name would also run one from the current directory.
        var executable = (searchPath ?? "").Split(Path.PathSeparator)
            .Where(Path.IsPathFullyQualified)
            .Select(folder => Path.Combine(folder, OperatingSystem.IsWindows() ? "azd.exe" : "azd"))
            .FirstOrDefault(File.Exists);
        if (executable is null)
        {
            return null;
        }

        var start = new ProcessStartInfo(executable, ["env", "get-values", "--output", "json", "--no-prompt"])
        {
            WorkingDirectory = directory,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        try
        {
            using var process = Process.Start(start);
            if (process is null)
            {
                return null;
            }

            process.StandardInput.Close();
            var output = process.StandardOutput.ReadToEndAsync();
            _ = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(Timeout))
            {
                process.Kill(entireProcessTree: true);
                return null;
            }

            return process.ExitCode == 0 && output.Wait(Timeout) ? Parse(output.Result) : null;
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or AggregateException)
        {
            return null;
        }
    }

    internal static AzdEnvironment? Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            string? Get(string name) =>
                document.RootElement.TryGetProperty(name, out var property)
                && property.ValueKind == JsonValueKind.String
                && property.GetString() is { } value
                && !string.IsNullOrWhiteSpace(value)
                && EnvFileDocument.TryEncodeValue(value, out _)
                    ? value
                    : null;

            var values = Names.Select(name => (name, value: Get(name)))
                .Where(pair => pair.value is not null)
                .ToDictionary(pair => pair.name, pair => pair.value!, StringComparer.Ordinal);
            return Endpoints.Any(values.ContainsKey) ? new(Get("AZURE_ENV_NAME") ?? "default", values) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
