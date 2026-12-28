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
        var (endpoint, auth) = settings.RequireImage();
        Assert.Equal("http://127.0.0.1:1234/", endpoint.AbsoluteUri);
        Assert.False(auth.IsEntra);
        Assert.Equal("api-key", auth.HeaderName);
        Assert.Equal("fake-key", auth.ApiKey);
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

        var (endpoint, auth) = settings.RequireTts();
        Assert.False(auth.IsEntra);
        Assert.Equal("Ocp-Apim-Subscription-Key", auth.HeaderName);
        Assert.Equal("speech-key", auth.ApiKey);
        Assert.Equal("https://example.cognitiveservices.azure.com/tts/", endpoint.AbsoluteUri);

        settings.SpeechKey = null;
        var (sttEndpoint, fallbackAuth) = settings.RequireStt();
        Assert.False(fallbackAuth.IsEntra);
        Assert.Equal("Ocp-Apim-Subscription-Key", fallbackAuth.HeaderName);
        Assert.Equal("foundry-key", fallbackAuth.ApiKey);
        Assert.Equal("https://example.cognitiveservices.azure.com/", sttEndpoint.AbsoluteUri);
    }

    [Fact]
    public void VideoFallsBackToFoundrySettingsButNeverSendsTheFoundryKeyToASeparateEndpoint()
    {
        var settings = new FoundrySettings
        {
            FoundryEndpoint = "https://foundry.services.ai.azure.com",
            FoundryApiKey = "foundry-key"
        };
        var (endpoint, auth) = settings.RequireVideo();
        Assert.Equal("https://foundry.services.ai.azure.com/", endpoint.AbsoluteUri);
        Assert.Equal("api-key", auth.HeaderName);
        Assert.Equal("foundry-key", auth.ApiKey);

        settings.VideoEndpoint = "https://video.services.ai.azure.com";
        var error = Assert.Throws<McpException>(() => settings.RequireVideo());
        Assert.Contains("VIDEO_KEY", error.Message);

        settings.VideoKey = "video-key";
        (endpoint, auth) = settings.RequireVideo();
        Assert.Equal("https://video.services.ai.azure.com/", endpoint.AbsoluteUri);
        Assert.Equal("video-key", auth.ApiKey);

        settings.AuthMode = "entra";
        settings.VideoKey = null;
        (endpoint, auth) = settings.RequireVideo();
        Assert.Equal("https://video.services.ai.azure.com/", endpoint.AbsoluteUri);
        Assert.Equal(EntraScopes.CognitiveServices, auth.EntraScope);
        Assert.Null(auth.ApiKey);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("apikey", false)]
    [InlineData("ApiKey", false)]
    [InlineData("entra", true)]
    [InlineData("ENTRA", true)]
    public void AuthModeParsesValidValuesAndDefaultsToApiKey(string? raw, bool expectEntra)
    {
        var settings = new FoundrySettings { AuthMode = raw };

        Assert.Equal(expectEntra ? FoundryAuthMode.Entra : FoundryAuthMode.ApiKey, settings.GetAuthMode());
    }

    [Fact]
    public void InvalidAuthModeIsRejected()
    {
        var settings = new FoundrySettings
        {
            AuthMode = "bearer",
            FoundryEndpoint = "https://example.services.ai.azure.com"
        };

        var error = Assert.Throws<McpException>(() => settings.RequireImage());

        Assert.Contains("FOUNDRY_AUTH_MODE", error.Message);
    }

    [Fact]
    public void EntraModeDoesNotRequireApiKeysAndUsesCognitiveServicesScope()
    {
        var settings = new FoundrySettings
        {
            AuthMode = "entra",
            FoundryEndpoint = "https://example.services.ai.azure.com",
            SpeechEndpoint = "https://example.cognitiveservices.azure.com"
        };

        var (imageEndpoint, imageAuth) = settings.RequireImage();
        Assert.Equal("https://example.services.ai.azure.com/", imageEndpoint.AbsoluteUri);
        Assert.True(imageAuth.IsEntra);
        Assert.Equal(EntraScopes.CognitiveServices, imageAuth.EntraScope);
        Assert.Null(imageAuth.BearerPrefix);

        var (ttsEndpoint, ttsAuth) = settings.RequireTts();
        Assert.Equal("https://example.cognitiveservices.azure.com/tts/", ttsEndpoint.AbsoluteUri);
        Assert.True(ttsAuth.IsEntra);
        Assert.Equal(EntraScopes.CognitiveServices, ttsAuth.EntraScope);
        Assert.Null(ttsAuth.BearerPrefix);

        var (sttEndpoint, sttAuth) = settings.RequireStt();
        Assert.Equal("https://example.cognitiveservices.azure.com/", sttEndpoint.AbsoluteUri);
        Assert.True(sttAuth.IsEntra);
        Assert.Equal(EntraScopes.CognitiveServices, sttAuth.EntraScope);
        Assert.Null(sttAuth.BearerPrefix);
    }

    [Fact]
    public void EntraModeRequiresSpeechCustomSubdomainEndpointAndRejectsRegionOnlyOrRegionalHosts()
    {
        var regionOnly = new FoundrySettings
        {
            AuthMode = "entra",
            SpeechRegion = "koreacentral"
        };

        var ttsError = Assert.Throws<McpException>(() => regionOnly.RequireTts());
        Assert.Contains("SPEECH_ENDPOINT", ttsError.Message);
        Assert.Contains("SPEECH_REGION", ttsError.Message);

        var sttError = Assert.Throws<McpException>(() => regionOnly.RequireStt());
        Assert.Contains("SPEECH_ENDPOINT", sttError.Message);
        Assert.Contains("SPEECH_REGION", sttError.Message);

        var missingBoth = new FoundrySettings { AuthMode = "entra" };
        Assert.Contains("SPEECH_ENDPOINT", Assert.Throws<McpException>(() => missingBoth.RequireTts()).Message);

        foreach (var regionalUrl in new[]
        {
            "https://koreacentral.api.cognitive.microsoft.com",
            "https://koreacentral.tts.speech.microsoft.com",
            "https://eastus.stt.speech.microsoft.com"
        })
        {
            var regional = new FoundrySettings { AuthMode = "entra", SpeechEndpoint = regionalUrl };
            Assert.Contains("custom subdomain", Assert.Throws<McpException>(() => regional.RequireTts()).Message);
            Assert.Contains("custom subdomain", Assert.Throws<McpException>(() => regional.RequireStt()).Message);
        }

        var loopback = new FoundrySettings { AuthMode = "entra", SpeechEndpoint = "http://127.0.0.1:4567" };
        Assert.Equal("http://127.0.0.1:4567/tts/", loopback.RequireTts().Endpoint.AbsoluteUri);
    }

    [Fact]
    public void SpeechResourceIdAddsAadPrefixOnlyToTtsInEntraModeAndRejectsMalformedValues()
    {
        const string validId = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-test/providers/Microsoft.CognitiveServices/accounts/cog-test";
        var settings = new FoundrySettings
        {
            AuthMode = "entra",
            SpeechEndpoint = "https://example.cognitiveservices.azure.com",
            SpeechResourceId = validId
        };

        var (_, ttsAuth) = settings.RequireTts();
        Assert.Equal($"aad#{validId}#", ttsAuth.BearerPrefix);

        var (_, sttAuth) = settings.RequireStt();
        Assert.Null(sttAuth.BearerPrefix);

        foreach (var badId in new[]
        {
            "not-a-resource-id",
            "/subscriptions/sub/resourceGroups/rg/providers/Microsoft.Storage/storageAccounts/acct",
            validId + "#extra",
            validId + " with-space",
            validId + "\r\nX-Injected: 1"
        })
        {
            settings.SpeechResourceId = badId;
            Assert.Contains("SPEECH_RESOURCE_ID", Assert.Throws<McpException>(() => settings.RequireTts()).Message);
        }
    }

    [Fact]
    public void AzureTenantIdValidationAllowsGuidsAndDomainsAndRejectsUnsafeCharacters()
    {
        var guidTenant = new FoundrySettings { AzureTenantId = "00000000-0000-0000-0000-000000000000" };
        Assert.Equal("00000000-0000-0000-0000-000000000000", guidTenant.GetAzureTenantId());

        var domainTenant = new FoundrySettings { AzureTenantId = "contoso.onmicrosoft.com" };
        Assert.Equal("contoso.onmicrosoft.com", domainTenant.GetAzureTenantId());

        var invalid = new FoundrySettings { AzureTenantId = "tenant; rm -rf /" };
        Assert.Contains("AZURE_TENANT_ID", Assert.Throws<McpException>(() => invalid.GetAzureTenantId()).Message);
    }

    [Fact]
    public void RelativeOutputAndInputRootsAreRejected()
    {
        var settings = new FoundrySettings { OutputDir = "relative", InputDir = "relative" };

        Assert.Throws<McpException>(() => settings.RequireOutputDirectory());
        Assert.Throws<McpException>(() => settings.GetInputDirectory());
    }

    [Theory]
    [InlineData("~")]
    [InlineData("$HOME")]
    [InlineData("${HOME}")]
    [InlineData("%USERPROFILE%")]
    [InlineData("%UserProfile%")]
    [InlineData("$env:USERPROFILE")]
    public void HomeExpressionsBecomeAbsoluteDirectories(string expression)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var settings = new FoundrySettings { OutputDir = expression, InputDir = $"{expression}/media/in" };

        Assert.Equal(Path.GetFullPath(home), settings.RequireOutputDirectory());
        Assert.Equal(Path.GetFullPath(Path.Combine(home, "media", "in")), settings.GetInputDirectory());
    }

    [Theory]
    [InlineData("~other/media")]
    [InlineData("$HOMEDIR/media")]
    [InlineData("media/~/out")]
    [InlineData("$UNKNOWN/media")]
    public void OnlyALeadingHomeExpressionIsExpanded(string value)
    {
        Assert.Equal(value, FoundrySettings.ExpandHome(value, "/home/user"));
        Assert.Throws<McpException>(() => new FoundrySettings { OutputDir = value }.RequireOutputDirectory());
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
            FOUNDRY_MEDIA_OUTPUT_DIR=${HOME}/out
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

    [Fact]
    public void InitWritesToTheHomeDirectoryAndOffersTheFirstEarlierFile()
    {
        using var temp = new TestDirectory();
        var home = temp.CreateDirectory("home");
        var binary = temp.CreateDirectory("binary");
        var project = temp.CreateDirectory("project");
        var target = Path.Combine(home, ".foundry-media", ".env");

        Assert.Equal(new InitPaths(target, null, true, home), FoundrySettings.GetInitPaths(null, home, binary, project));

        foreach (var directory in new[] { temp.CreateDirectory(Path.Combine("home", "foundry-media-mcp")), project, binary })
        {
            var earlier = Path.Combine(directory, ".env");
            File.WriteAllText(earlier, "SPEECH_REGION=koreacentral");
            Assert.Equal(new InitPaths(target, earlier, true, home), FoundrySettings.GetInitPaths(null, home, binary, project));
        }

        var custom = Path.Combine(temp.Path, "custom.env");
        Assert.Equal(new InitPaths(custom, HomeDirectory: home), FoundrySettings.GetInitPaths(custom, home, binary, project));
        Assert.Throws<InvalidOperationException>(() => FoundrySettings.GetInitPaths("relative.env", home, binary, project));
    }

    [Fact]
    public void ServerPrefersSettingsInTheHomeDirectoryOverEarlierLocations()
    {
        using var temp = new TestDirectory();
        var home = temp.CreateDirectory("home");
        var binary = temp.CreateDirectory("binary");
        var beside = Path.Combine(binary, ".env");
        File.WriteAllText(beside, "");
        Assert.Equal(beside, FoundrySettings.FindEnvFile(null, home, binary, null));

        temp.CreateDirectory(Path.Combine("home", ".foundry-media"));
        var preferred = Path.Combine(home, ".foundry-media", ".env");
        File.WriteAllText(preferred, "");
        Assert.Equal(preferred, FoundrySettings.FindEnvFile(null, home, binary, null));
    }
}
