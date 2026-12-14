using ModelContextProtocol;

namespace FoundryMediaMcp.Tests;

public sealed class FoundrySettingsTests
{
    [Fact]
    public void MissingImageConfigurationFailsOnlyWhenRequired()
    {
        var settings = new FoundrySettings();

        var error = Assert.Throws<McpException>(() => settings.RequireImage());

        Assert.Contains("FOUNDRY_ENDPOINT", error.Message);
    }

    [Fact]
    public void RejectsInsecureRemoteEndpointButAllowsLoopbackForTests()
    {
        var settings = new FoundrySettings
        {
            FoundryEndpoint = "http://example.com",
            FoundryApiKey = "fake-key"
        };
        Assert.Throws<McpException>(() => settings.RequireImage());

        settings.FoundryEndpoint = "http://127.0.0.1:1234";
        var (endpoint, key) = settings.RequireImage();
        Assert.Equal("http://127.0.0.1:1234/", endpoint.AbsoluteUri);
        Assert.Equal("fake-key", key);
    }

    [Fact]
    public void SpeechUsesItsOwnKeyFirstAndOtherwiseFallsBackToFoundryKey()
    {
        var settings = new FoundrySettings
        {
            FoundryApiKey = "foundry-key",
            SpeechKey = "speech-key",
            SpeechEndpoint = "https://example.cognitiveservices.azure.com"
        };

        var (endpoint, key) = settings.RequireTts();
        Assert.Equal("speech-key", key);
        Assert.Equal("https://example.cognitiveservices.azure.com/tts/", endpoint.AbsoluteUri);

        settings.SpeechKey = null;
        var (sttEndpoint, fallbackKey) = settings.RequireStt();
        Assert.Equal("foundry-key", fallbackKey);
        Assert.Equal("https://example.cognitiveservices.azure.com/", sttEndpoint.AbsoluteUri);
    }

    [Fact]
    public void RelativeOutputAndInputRootsAreRejected()
    {
        var settings = new FoundrySettings { OutputDir = "relative", InputRoot = "relative" };

        Assert.Throws<McpException>(() => settings.RequireOutputDirectory());
        Assert.Throws<McpException>(() => settings.GetInputRoot());
    }

    [Fact]
    public void EnvFileFillsOnlyValuesMissingFromTheProcessEnvironment()
    {
        using var temp = new TestDirectory();
        var file = Path.Combine(temp.Path, ".env");
        File.WriteAllText(file, """
            # comment
            FOUNDRY_ENDPOINT=https://file.example.com
            FOUNDRY_API_KEY="file-key"
            SPEECH_REGION=koreacentral
            OUTPUT_DIR=${HOME}/out
            """);
        var environment = new Dictionary<string, string>
        {
            ["FOUNDRY_ENDPOINT"] = "https://env.example.com",
            ["SPEECH_REGION"] = "  "
        };

        var settings = FoundrySettings.FromSources(
            name => environment.GetValueOrDefault(name),
            FoundrySettings.ReadEnvFile(FoundrySettings.FindEnvFile(file)));

        Assert.Equal("https://env.example.com", settings.FoundryEndpoint);
        Assert.Equal("file-key", settings.FoundryApiKey);
        Assert.Equal("koreacentral", settings.SpeechRegion);
        Assert.Equal("${HOME}/out", settings.OutputDir);
        Assert.Equal("MAI-Image-2.7", settings.ImageDeployment);
    }

    [Fact]
    public void EnvFileOverrideMustBeAbsoluteAndMissingFilesLoadNothing()
    {
        Assert.Throws<InvalidOperationException>(() => FoundrySettings.FindEnvFile("relative.env"));

        var missing = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.env");
        Assert.Null(FoundrySettings.FindEnvFile(missing));
        Assert.Empty(FoundrySettings.ReadEnvFile(null));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InitUsesExistingLoadLocationOrTheAppropriateCreationLocation(bool developmentBuild)
    {
        using var temp = new TestDirectory();
        var binary = temp.CreateDirectory("binary");
        var project = developmentBuild ? temp.CreateDirectory("project") : null;
        var binaryEnv = Path.Combine(binary, ".env");
        var projectEnv = project is null ? null : Path.Combine(project, ".env");

        Assert.Equal(projectEnv ?? binaryEnv, FoundrySettings.GetInitEnvFilePath(null, binary, project));
        if (projectEnv is not null)
        {
            File.WriteAllText(projectEnv, "SPEECH_REGION=koreacentral");
            Assert.Equal(projectEnv, FoundrySettings.GetInitEnvFilePath(null, binary, project));
        }

        File.WriteAllText(binaryEnv, "SPEECH_REGION=eastus");
        Assert.Equal(binaryEnv, FoundrySettings.GetInitEnvFilePath(null, binary, project));

        var missingOverride = Path.Combine(temp.Path, "custom.env");
        Assert.Equal(missingOverride, FoundrySettings.GetInitEnvFilePath(missingOverride, binary, project));
        Assert.Throws<InvalidOperationException>(() => FoundrySettings.GetInitEnvFilePath("relative.env", binary, project));
    }
}
