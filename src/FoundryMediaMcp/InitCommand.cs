using System.Text;
using ModelContextProtocol;

namespace FoundryMediaMcp;

internal static class InitCommand
{
    private static readonly (string Name, bool Secret, string Hint)[] ApiKeyFields =
    [
        ("FOUNDRY_ENDPOINT", false, "optional image and video HTTPS endpoint"),
        ("FOUNDRY_API_KEY", true, "optional image and video key; also used when SPEECH_KEY is empty"),
        ("MAI_IMAGE_DEPLOYMENT", false, "empty uses MAI-Image-2.7"),
        ("SPEECH_ENDPOINT", false, "optional Speech HTTPS endpoint"),
        ("SPEECH_REGION", false, "used when SPEECH_ENDPOINT is empty"),
        ("SPEECH_KEY", true, "empty uses FOUNDRY_API_KEY"),
        ("VIDEO_ENDPOINT", false, "optional HTTPS endpoint of a separate video resource; empty uses FOUNDRY_ENDPOINT"),
        ("VIDEO_KEY", true, "required with VIDEO_ENDPOINT; otherwise empty uses FOUNDRY_API_KEY"),
        ("FOUNDRY_MEDIA_OUTPUT_DIR", false, "folder for generated files; absolute path or ~"),
        ("FOUNDRY_MEDIA_INPUT_DIR", false, "folder to read input files from; absolute path or ~")
    ];

    private static readonly (string Name, bool Secret, string Hint)[] EntraFields =
    [
        ("AZURE_TENANT_ID", false, "optional Microsoft Entra tenant ID; empty uses CLI default"),
        ("FOUNDRY_ENDPOINT", false, "optional image and video HTTPS endpoint"),
        ("MAI_IMAGE_DEPLOYMENT", false, "empty uses MAI-Image-2.7"),
        ("SPEECH_ENDPOINT", false, "Speech custom subdomain HTTPS endpoint; required for Speech with Entra ID"),
        ("SPEECH_RESOURCE_ID", false, "optional Speech ARM resource ID for TTS aad# bearer format"),
        ("VIDEO_ENDPOINT", false, "optional HTTPS endpoint of a separate video resource; empty uses FOUNDRY_ENDPOINT"),
        ("FOUNDRY_MEDIA_OUTPUT_DIR", false, "folder for generated files; absolute path or ~"),
        ("FOUNDRY_MEDIA_INPUT_DIR", false, "folder to read input files from; absolute path or ~")
    ];

    internal static int Run(
        string[] args,
        IInitConsole console,
        Func<InitPaths>? resolvePaths = null,
        Func<AzdEnvironment?>? readAzd = null)
    {
        if (args.Length != 0)
        {
            console.WriteError("Usage: foundry-media init");
            return 1;
        }

        if (!console.IsInteractive)
        {
            console.WriteError("init requires an interactive terminal; redirected input or output is not supported.");
            return 1;
        }

        try
        {
            var paths = resolvePaths?.Invoke()
                ?? FoundrySettings.GetInitPaths(Environment.GetEnvironmentVariable(FoundrySettings.EnvFileVariable));
            var path = Path.GetFullPath(paths.Target);
            RejectLink(path);
            var existed = File.Exists(path);
            var original = existed ? File.ReadAllText(path) : "";
            var importFrom = existed ? null : paths.ImportFrom;
            var document = new EnvFileDocument(importFrom is null ? original : File.ReadAllText(importFrom));
            var values = new Dictionary<string, string>(StringComparer.Ordinal);

            console.WriteLine($"Configuration file: {path}");
            if (importFrom is not null)
            {
                console.WriteLine($"Starting from the settings in {importFrom}");
            }

            console.WriteLine("Escape or Ctrl+C cancels without saving.");
            console.WriteLine("Process environment variables still take precedence over this file.");
            var azd = readAzd?.Invoke();
            if (azd is not null)
            {
                console.WriteLine($"Found the azd environment '{azd.Name}'. Its values are offered as defaults; change any of them as you go.");
            }
            else if (readAzd is not null)
            {
                console.WriteLine("No azd environment found. To fill in values automatically, run init from your azd project folder.");
            }

            var authMode = PromptAuthMode(document, console, azd);
            values["FOUNDRY_AUTH_MODE"] = authMode;

            var isEntra = authMode.Equals("entra", StringComparison.OrdinalIgnoreCase);
            if (isEntra
                && (!string.IsNullOrEmpty(document.Values.GetValueOrDefault("FOUNDRY_API_KEY"))
                    || !string.IsNullOrEmpty(document.Values.GetValueOrDefault("SPEECH_KEY"))
                    || !string.IsNullOrEmpty(document.Values.GetValueOrDefault("VIDEO_KEY"))))
            {
                console.WriteLine("Note: Existing API key entries in .env are unused when FOUNDRY_AUTH_MODE=entra.");
            }

            var fields = isEntra ? EntraFields : ApiKeyFields;
            var replaceSaved = azd is not null && ConfirmReplacingSavedValues(document, console, azd, fields);
            if (azd is not null && !isEntra)
            {
                console.WriteLine("azd does not provide API keys. Copy them from the Azure portal or 'az cognitiveservices account keys list'.");
            }

            foreach (var (name, secret, hint) in fields)
            {
                var current = document.Values.GetValueOrDefault(name, "");
                var (source, enter) = ("", "keep");
                if (!secret && azd?.Values.GetValueOrDefault(name) is { } suggested
                    && suggested != current && (current.Length == 0 || replaceSaved))
                {
                    current = suggested;
                    (source, enter) = (" from azd", "use");
                }
                else if (current.Length == 0 && FoundrySettings.GetDefaultFolder(name, paths.HomeDirectory) is { } folder)
                {
                    current = folder;
                    (source, enter) = (" by default", "use");
                }

                var display = secret ? (current.Length == 0 ? "empty" : "set, hidden") : current;
                while (true)
                {
                    console.WriteLine($"{name} [{display}]{source} ({hint}) (Enter: {enter}, !clear: clear)");
                    var input = console.ReadLine(secret);
                    if (input is null)
                    {
                        throw new OperationCanceledException();
                    }

                    var value = input == "" ? current : input == "!clear" ? "" : input;
                    if (!EnvFileDocument.TryEncodeValue(value, out _))
                    {
                        console.WriteLine("Value cannot be saved losslessly as a single .env line. Enter a different value.");
                        continue;
                    }

                    if (name is "FOUNDRY_MEDIA_OUTPUT_DIR" or "FOUNDRY_MEDIA_INPUT_DIR" && value.Length > 0)
                    {
                        try
                        {
                            var absolute = FoundrySettings.RequireAbsolutePath(
                                value, name, paths.HomeDirectory ?? FoundrySettings.GetHomeDirectory());
                            if (absolute != value)
                            {
                                console.WriteLine($"{name} will be saved as {absolute}");
                                value = absolute;
                            }
                        }
                        catch (McpException ex)
                        {
                            console.WriteLine(ex.Message);
                            continue;
                        }
                    }

                    values[name] = value;
                    break;
                }
            }

            var content = document.Update(values);
            console.WriteLine(existed ? "Save changes to the existing file? [y/N]" : "Save this configuration? [y/N]");
            var confirmation = console.ReadLine(secret: false);
            if (confirmation is null)
            {
                throw new OperationCanceledException();
            }

            if (!IsYes(confirmation))
            {
                console.WriteLine("Not saved.");
                return 0;
            }

            Save(path, content, existed, original, paths.CreateDirectory);
            console.WriteLine($"Saved configuration to {path}");
            CreateFolders(values, paths.HomeDirectory, console);
            if (importFrom is not null)
            {
                console.WriteLine($"{importFrom} is no longer needed. Delete it, especially if it contains API keys.");
            }

            return 0;
        }
        catch (OperationCanceledException)
        {
            console.WriteLine("Cancelled; no configuration was saved.");
            return 1;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException
            or ArgumentException or NotSupportedException or System.Security.SecurityException)
        {
            // Exception messages can contain file content or secret input.
            console.WriteError("Could not initialize the .env file. Check its absolute path, permissions and single-line dotenv syntax; links are not supported.");
            return 1;
        }
    }

    private static void CreateFolders(Dictionary<string, string> values, string? home, IInitConsole console)
    {
        foreach (var name in new[] { "FOUNDRY_MEDIA_OUTPUT_DIR", "FOUNDRY_MEDIA_INPUT_DIR" })
        {
            var folder = values[name].Length > 0 ? values[name] : FoundrySettings.GetDefaultFolder(name, home);
            if (folder is null || Directory.Exists(folder))
            {
                continue;
            }

            try
            {
                Directory.CreateDirectory(folder);
                console.WriteLine($"Created {folder}");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                console.WriteLine($"Could not create {folder}. Create it yourself, or run init again to choose another {name}.");
            }
        }
    }

    private static bool ConfirmReplacingSavedValues(
        EnvFileDocument document,
        IInitConsole console,
        AzdEnvironment azd,
        (string Name, bool Secret, string Hint)[] fields)
    {
        var different = fields.Select(field => field.Name)
            .Where(name => azd.Values.TryGetValue(name, out var value)
                && document.Values.GetValueOrDefault(name, "") is { Length: > 0 } saved
                && saved != value)
            .ToArray();
        if (different.Length == 0)
        {
            return false;
        }

        console.WriteLine($"Saved settings differ from azd: {string.Join(", ", different)}. Use the azd values as defaults instead? [y/N]");
        return IsYes(console.ReadLine(secret: false) ?? throw new OperationCanceledException());
    }

    private static bool IsYes(string input) =>
        input.Equals("y", StringComparison.OrdinalIgnoreCase) || input.Equals("yes", StringComparison.OrdinalIgnoreCase);

    private static string PromptAuthMode(EnvFileDocument document, IInitConsole console, AzdEnvironment? azd)
    {
        var current = document.Values.GetValueOrDefault("FOUNDRY_AUTH_MODE", "");
        if (current.Length == 0
            && string.Equals(azd?.Values.GetValueOrDefault(AzdEnvironment.DisableLocalAuth), "true", StringComparison.OrdinalIgnoreCase))
        {
            console.WriteLine("The azd environment turns off API keys, so the default is entra.");
            current = "entra";
        }

        while (true)
        {
            console.WriteLine($"FOUNDRY_AUTH_MODE [{current}] (apikey or entra; empty uses apikey) (Enter: keep, !clear: clear)");
            var input = console.ReadLine(secret: false);
            if (input is null)
            {
                throw new OperationCanceledException();
            }

            var value = input == "" ? current : input == "!clear" ? "" : input;
            if (!EnvFileDocument.TryEncodeValue(value, out _))
            {
                console.WriteLine("Value cannot be saved losslessly as a single .env line. Enter a different value.");
                continue;
            }

            if (value.Length == 0)
            {
                return "";
            }

            if (value.Equals("apikey", StringComparison.OrdinalIgnoreCase))
            {
                return "apikey";
            }

            if (value.Equals("entra", StringComparison.OrdinalIgnoreCase))
            {
                return "entra";
            }

            console.WriteLine("FOUNDRY_AUTH_MODE must be 'apikey', 'entra', or empty.");
        }
    }

    private static void Save(string path, string content, bool existed, string original, bool createDirectory)
    {
        var directory = Path.GetDirectoryName(path) ?? throw new IOException("A configuration file path is required.");
        if (createDirectory && !Directory.Exists(directory))
        {
            if (OperatingSystem.IsWindows())
            {
                Directory.CreateDirectory(directory);
            }
            else
            {
                Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }

        var temporary = Path.Combine(directory, $".foundry-media-{Guid.NewGuid():N}.tmp");
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows())
            {
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            using (var stream = new FileStream(temporary, options))
            {
                if (!OperatingSystem.IsWindows())
                {
                    File.SetUnixFileMode(temporary, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                }

                using var writer = new StreamWriter(stream, new UTF8Encoding(false));
                writer.Write(content);
            }

            RejectLink(path);
            if (existed && (!File.Exists(path) || File.ReadAllText(path) != original))
            {
                throw new IOException("The configuration changed while init was running.");
            }

            File.Move(temporary, path, overwrite: existed);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    private static void RejectLink(string path)
    {
        for (var entry = path; entry is not null; entry = Path.GetDirectoryName(entry))
        {
            var info = new FileInfo(entry);
            if (info.LinkTarget is not null
                || ((File.Exists(entry) || Directory.Exists(entry)) && (info.Attributes & FileAttributes.ReparsePoint) != 0))
            {
                throw new IOException("Linked configuration paths are not supported.");
            }
        }
    }
}

internal interface IInitConsole
{
    bool IsInteractive { get; }
    string? ReadLine(bool secret);
    void WriteLine(string message);
    void WriteError(string message);
}

internal sealed class TerminalInitConsole : IInitConsole
{
    public bool IsInteractive => !Console.IsInputRedirected && !Console.IsOutputRedirected;

    public string? ReadLine(bool secret)
    {
        var previous = Console.TreatControlCAsInput;
        Console.TreatControlCAsInput = true;
        try
        {
            var value = new StringBuilder();
            while (true)
            {
                var key = Console.ReadKey(intercept: true);
                if (key.Key == ConsoleKey.Escape
                    || (key.Modifiers.HasFlag(ConsoleModifiers.Control) && key.Key == ConsoleKey.C))
                {
                    Console.WriteLine();
                    throw new OperationCanceledException();
                }

                if (key.Modifiers.HasFlag(ConsoleModifiers.Control) && key.Key is ConsoleKey.D or ConsoleKey.Z)
                {
                    Console.WriteLine();
                    return null;
                }

                if (key.Key == ConsoleKey.Enter)
                {
                    Console.WriteLine();
                    return value.ToString();
                }

                if (key.Key == ConsoleKey.Backspace && value.Length > 0)
                {
                    value.Length--;
                    if (!secret)
                    {
                        Console.Write("\b \b");
                    }
                }
                else if (!char.IsControl(key.KeyChar))
                {
                    value.Append(key.KeyChar);
                    if (!secret)
                    {
                        Console.Write(key.KeyChar);
                    }
                }
            }
        }
        finally
        {
            Console.TreatControlCAsInput = previous;
        }
    }

    public void WriteLine(string message) => Console.WriteLine(message);
    public void WriteError(string message) => Console.Error.WriteLine(message);
}
