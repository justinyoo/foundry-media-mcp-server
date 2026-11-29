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
}
