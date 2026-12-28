using System.Diagnostics;

namespace FoundryMediaMcp.Tests;

public sealed class InitCommandTests
{
    [Fact]
    public void CreatesConfigurationWithoutPrintingSecrets()
    {
        using var temp = new TestDirectory();
        var path = Path.Combine(temp.Path, ".env");
        var console = new FakeConsole(
            "", "https://image.example.com", "fake-foundry-key", "", "", "koreacentral", "fake-speech-key",
            "https://video.example.com", "fake-video-key", "", "", "y");

        var exit = InitCommand.Run([], console, () => new(path));
        var settings = FoundrySettings.FromSources(_ => null, FoundrySettings.ReadEnvFile(path));

        Assert.Equal(0, exit);
        Assert.Equal(FoundryAuthMode.ApiKey, settings.GetAuthMode());
        Assert.Equal("https://image.example.com", settings.FoundryEndpoint);
        Assert.Equal("fake-foundry-key", settings.FoundryApiKey);
        Assert.Equal("MAI-Image-2.7", settings.ImageDeployment);
        Assert.Equal("koreacentral", settings.SpeechRegion);
        Assert.Equal("fake-speech-key", settings.SpeechKey);
        Assert.Equal("https://video.example.com", settings.VideoEndpoint);
        Assert.Equal("fake-video-key", settings.VideoKey);
        Assert.Equal([false, false, true, false, false, false, true, false, true, false, false, false], console.SecretReads);
        Assert.DoesNotContain("fake-foundry-key", console.Output);
        Assert.DoesNotContain("fake-video-key", console.Output);
        Assert.DoesNotContain("fake-speech-key", console.Output);
        Assert.Contains(path, console.Output);
        Assert.Empty(console.Errors);
        Assert.Single(Directory.GetFiles(temp.Path));
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
        }
    }

    [Fact]
    public void CreatesEntraConfigurationWithoutPromptingForApiKeysAndRepromptsInvalidAuthMode()
    {
        using var temp = new TestDirectory();
        var path = Path.Combine(temp.Path, ".env");
        File.WriteAllText(path, "FOUNDRY_API_KEY=existing-secret-key\n");
        const string resourceId = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-test/providers/Microsoft.CognitiveServices/accounts/cog-test";
        var console = new FakeConsole(
            "invalid-mode",
            "ENTRA",
            "00000000-0000-0000-0000-000000000000",
            "https://example.services.ai.azure.com",
            "",
            "https://example.cognitiveservices.azure.com",
            resourceId,
            "https://video.example.com",
            "",
            "",
            "y");

        var exit = InitCommand.Run([], console, () => new(path));
        var settings = FoundrySettings.FromSources(_ => null, FoundrySettings.ReadEnvFile(path));

        Assert.Equal(0, exit);
        Assert.Equal(FoundryAuthMode.Entra, settings.GetAuthMode());
        Assert.Equal("entra", settings.AuthMode);
        Assert.Equal("00000000-0000-0000-0000-000000000000", settings.AzureTenantId);
        Assert.Equal("https://example.services.ai.azure.com", settings.FoundryEndpoint);
        Assert.Equal("https://example.cognitiveservices.azure.com", settings.SpeechEndpoint);
        Assert.Equal(resourceId, settings.SpeechResourceId);
        Assert.All(console.SecretReads, isSecret => Assert.False(isSecret));
        Assert.Contains("must be 'apikey', 'entra', or empty", console.Output);
        Assert.Contains("Existing API key entries in .env are unused", console.Output);
        Assert.DoesNotContain("existing-secret-key", console.Output);
        Assert.DoesNotContain("FOUNDRY_API_KEY [", console.Output);
        Assert.DoesNotContain("SPEECH_KEY [", console.Output);
        Assert.DoesNotContain("VIDEO_KEY [", console.Output);
        Assert.DoesNotContain("SPEECH_REGION [", console.Output);
        Assert.Equal("https://video.example.com", settings.VideoEndpoint);
    }

    [Fact]
    public void UpdatesOnlySelectedValuesAndPreservesCommentsAndOtherVariables()
    {
        using var temp = new TestDirectory();
        var path = Path.Combine(temp.Path, ".env");
        File.WriteAllText(path, """
            # Keep this comment.
            CUSTOM="keep # this"
            FOUNDRY_ENDPOINT=https://old.example.com
            FOUNDRY_API_KEY='existing-secret' # keep this note
            SPEECH_KEY=old-speech-secret
            """);
        var console = new FakeConsole("", "", "", "", "", "koreacentral", "!clear", "", "", "", "", "yes");

        Assert.Equal(0, InitCommand.Run([], console, () => new(path)));

        var saved = File.ReadAllText(path);
        var values = FoundrySettings.ReadEnvFile(path);
        Assert.Contains("# Keep this comment.", saved);
        Assert.Contains("CUSTOM=\"keep # this\"", saved);
        Assert.Contains("FOUNDRY_API_KEY='existing-secret' # keep this note", saved);
        Assert.Equal("https://old.example.com", values["FOUNDRY_ENDPOINT"]);
        Assert.Equal("existing-secret", values["FOUNDRY_API_KEY"]);
        Assert.Equal("koreacentral", values["SPEECH_REGION"]);
        Assert.Equal("", values["SPEECH_KEY"]);
        Assert.DoesNotContain("existing-secret", console.Output);
        Assert.DoesNotContain("old-speech-secret", console.Output);
        Assert.Contains("set, hidden", console.Output);
        Assert.Contains("SPEECH_KEY [set, hidden] (empty uses FOUNDRY_API_KEY) (Enter: keep, !clear: clear)", console.Output);
    }

    [Fact]
    public void ChangedDuplicateAssignmentsRetainTheirCommentsAndReadBackCorrectly()
    {
        var document = new EnvFileDocument("SPEECH_REGION=first # first note\r\nSPEECH_REGION=second # second note\r\n");

        var updated = document.Update(new Dictionary<string, string> { ["SPEECH_REGION"] = "koreacentral" });

        Assert.Contains("# first note\r\n", updated);
        Assert.Contains("# second note\r\n", updated);
        Assert.Equal("koreacentral", FoundrySettings.ParseEnvText(updated)["SPEECH_REGION"]);
    }

    [Theory]
    [InlineData("'old # fake-key' # owner's note")]
    [InlineData("\"old # fake-key\" # owner's note")]
    [InlineData("old-fake-key # owner's note")]
    public void ReplacingKeysPreservesOnlyTheActualInlineComment(string assignment)
    {
        var document = new EnvFileDocument($"FOUNDRY_API_KEY={assignment}\n");

        var updated = document.Update(new Dictionary<string, string> { ["FOUNDRY_API_KEY"] = "replacement-key" });

        Assert.Contains("# owner's note", updated);
        Assert.DoesNotContain("fake-key", updated);
        Assert.Equal("replacement-key", FoundrySettings.ParseEnvText(updated)["FOUNDRY_API_KEY"]);
    }

    [Theory]
    [InlineData(@"C:\Users\Example User\files")]
    [InlineData("has # comment = and spaces")]
    [InlineData("single'quote")]
    [InlineData("double\"quote")]
    [InlineData("both'and\"quotes")]
    [InlineData("${HOME}/literal")]
    [InlineData("한국어 경로")]
    [InlineData("")]
    public void ValuesRoundTripThroughTheServerParser(string value)
    {
        var document = new EnvFileDocument("");

        Assert.True(EnvFileDocument.TryEncodeValue(value, out _));
        var updated = document.Update(new Dictionary<string, string> { ["FOUNDRY_API_KEY"] = value });

        Assert.Equal(value, FoundrySettings.ParseEnvText(updated)["FOUNDRY_API_KEY"]);
        _ = new EnvFileDocument(updated);
    }

    [Theory]
    [InlineData("fake-secret\nINJECTED=value")]
    [InlineData("fake-secret\rINJECTED=value")]
    [InlineData("fake-secret\0")]
    [InlineData("fake-secret\u001b")]
    [InlineData("  fake-secret  ")]
    [InlineData("fake-secret ' # and \"quotes")]
    public void UnsafeInputIsRejectedWithoutEchoingIt(string value)
    {
        using var temp = new TestDirectory();
        var path = Path.Combine(temp.Path, ".env");
        var console = new FakeConsole("", "", value, "replacement-key", "", "", "", "", "", "", "", "", "y");

        Assert.Equal(0, InitCommand.Run([], console, () => new(path)));

        Assert.Equal("replacement-key", FoundrySettings.ReadEnvFile(path)["FOUNDRY_API_KEY"]);
        Assert.DoesNotContain("fake-secret", console.Output);
        Assert.Contains("cannot be saved losslessly", console.Output);
    }

    [Fact]
    public void AzdValuesBecomeDefaultsThatCanBeAcceptedChangedOrCleared()
    {
        using var temp = new TestDirectory();
        var path = Path.Combine(temp.Path, ".env");
        var azd = AzdEnvironment.Parse("""
            {"AZURE_ENV_NAME":"media","DISABLE_LOCAL_AUTH":"true","AZURE_TENANT_ID":"contoso.onmicrosoft.com",
             "FOUNDRY_ENDPOINT":"https://image.example.com","MAI_IMAGE_DEPLOYMENT":"MAI-Image-2.7",
             "SPEECH_ENDPOINT":"https://speech.example.com","SPEECH_RESOURCE_ID":"/subscriptions/s","VIDEO_ENDPOINT":"",
             "FOUNDRY_API_KEY":"azd-secret","FOUNDRY_MEDIA_OUTPUT_DIR":"/from/azd"}
            """);
        var console = new FakeConsole("", "", "", "my-image", "", "!clear", "", "", "", "y");

        Assert.Equal(0, InitCommand.Run([], console, () => new(path), () => azd));

        var values = FoundrySettings.ReadEnvFile(path);
        Assert.Equal("entra", values["FOUNDRY_AUTH_MODE"]);
        Assert.Equal("contoso.onmicrosoft.com", values["AZURE_TENANT_ID"]);
        Assert.Equal("https://image.example.com", values["FOUNDRY_ENDPOINT"]);
        Assert.Equal("my-image", values["MAI_IMAGE_DEPLOYMENT"]);
        Assert.Equal("https://speech.example.com", values["SPEECH_ENDPOINT"]);
        Assert.Equal("", values["SPEECH_RESOURCE_ID"]);
        Assert.Equal("", values["VIDEO_ENDPOINT"]);
        Assert.Equal("", values["FOUNDRY_MEDIA_OUTPUT_DIR"]);
        Assert.DoesNotContain("FOUNDRY_API_KEY", values.Keys);
        Assert.Contains("Found the azd environment 'media'", console.Output);
        Assert.Contains("FOUNDRY_ENDPOINT [https://image.example.com] from azd", console.Output);
        Assert.DoesNotContain("azd-secret", console.Output);
    }

    [Theory]
    [InlineData("", "https://saved.example.com")]
    [InlineData("y", "https://azd.example.com")]
    public void SavedValuesAreReplacedByAzdOnlyAfterConfirmation(string answer, string expected)
    {
        using var temp = new TestDirectory();
        var path = Path.Combine(temp.Path, ".env");
        File.WriteAllText(path, "FOUNDRY_AUTH_MODE=entra\nFOUNDRY_ENDPOINT=https://saved.example.com\n");
        var azd = AzdEnvironment.Parse(
            """{"FOUNDRY_ENDPOINT":"https://azd.example.com","VIDEO_ENDPOINT":"https://video.example.com"}""");
        var console = new FakeConsole("", answer, "", "", "", "", "", "", "", "", "y");

        Assert.Equal(0, InitCommand.Run([], console, () => new(path), () => azd));

        var values = FoundrySettings.ReadEnvFile(path);
        Assert.Equal(expected, values["FOUNDRY_ENDPOINT"]);
        Assert.Equal("https://video.example.com", values["VIDEO_ENDPOINT"]);
        Assert.Contains("Saved settings differ from azd: FOUNDRY_ENDPOINT.", console.Output);
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("not json")]
    [InlineData("""{"AZURE_TENANT_ID":"from-another-app"}""")]
    [InlineData("""{"FOUNDRY_ENDPOINT":"https://example.com\u001b[2J"}""")]
    public void UnusableAzdOutputIsIgnored(string output) => Assert.Null(AzdEnvironment.Parse(output));

    [Fact]
    public void AzdIsRunInTheProjectFolderAndItsFailuresAreIgnored()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var temp = new TestDirectory();
        var bin = temp.CreateDirectory("bin");
        var project = temp.CreateDirectory("project");
        Assert.Null(AzdEnvironment.Read(bin, project));

        var azd = Path.Combine(bin, "azd");
        File.WriteAllText(azd, """
            #!/bin/sh
            [ -f here ] || { echo "ERROR: no project exists"; exit 1; }
            echo "WARNING: update available" >&2
            printf '{"AZURE_ENV_NAME":"%s","FOUNDRY_ENDPOINT":"https://example.com"}' "$*"
            """.ReplaceLineEndings("\n"));
        File.SetUnixFileMode(azd, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Assert.Null(AzdEnvironment.Read(bin, project));

        File.WriteAllText(Path.Combine(project, "here"), "");
        var environment = AzdEnvironment.Read($"relative{Path.PathSeparator}{bin}", project);
        Assert.Equal("env get-values --output json --no-prompt", environment?.Name);
        Assert.Equal("https://example.com", environment?.Values["FOUNDRY_ENDPOINT"]);
    }

    [Fact]
    public void FoldersAreSavedAsAbsolutePathsAndInvalidOnesAreAskedAgain()
    {
        using var temp = new TestDirectory();
        var path = Path.Combine(temp.Path, ".env");
        File.WriteAllText(path, "FOUNDRY_MEDIA_OUTPUT_DIR='~/media/out'\n");
        var console = new FakeConsole(
            "", "", "", "", "", "", "", "", "", "", "relative/in", "%USERPROFILE%/media/in", "y");

        var home = temp.CreateDirectory("home");
        Assert.Equal(0, InitCommand.Run([], console, () => new(path, HomeDirectory: home)));

        var values = FoundrySettings.ReadEnvFile(path);
        Assert.Equal(Path.Combine(home, "media", "out"), values["FOUNDRY_MEDIA_OUTPUT_DIR"]);
        Assert.Equal(Path.Combine(home, "media", "in"), values["FOUNDRY_MEDIA_INPUT_DIR"]);
        Assert.True(Directory.Exists(values["FOUNDRY_MEDIA_OUTPUT_DIR"]));
        Assert.True(Directory.Exists(values["FOUNDRY_MEDIA_INPUT_DIR"]));
        Assert.Contains($"FOUNDRY_MEDIA_OUTPUT_DIR will be saved as {values["FOUNDRY_MEDIA_OUTPUT_DIR"]}", console.Output);
        Assert.Contains("FOUNDRY_MEDIA_INPUT_DIR must be an absolute directory path", console.Output);
    }

    [Fact]
    public void DefaultFoldersAreOfferedSavedAndCreated()
    {
        using var temp = new TestDirectory();
        var path = Path.Combine(temp.Path, ".env");
        var output = Path.Combine(temp.Path, "foundry-media", "output");
        var input = Path.Combine(temp.Path, "foundry-media", "input");
        InitPaths Resolve() => new(path, HomeDirectory: temp.Path);

        var declined = new FakeConsole("", "", "", "", "", "", "", "", "", "", "", "n");
        Assert.Equal(0, InitCommand.Run([], declined, Resolve));
        Assert.False(Directory.Exists(Path.Combine(temp.Path, "foundry-media")));

        // A file in the way of one folder must not lose the saved settings or the other folder.
        temp.CreateDirectory("foundry-media");
        File.WriteAllText(input, "");
        var console = new FakeConsole("", "", "", "", "", "", "", "", "", "", "", "y");
        Assert.Equal(0, InitCommand.Run([], console, Resolve));

        var values = FoundrySettings.ReadEnvFile(path);
        Assert.Equal(output, values["FOUNDRY_MEDIA_OUTPUT_DIR"]);
        Assert.Equal(input, values["FOUNDRY_MEDIA_INPUT_DIR"]);
        Assert.True(Directory.Exists(output));
        Assert.Contains($"FOUNDRY_MEDIA_OUTPUT_DIR [{output}] by default", console.Output);
        Assert.Contains($"Created {output}", console.Output);
        Assert.Contains($"Could not create {input}", console.Output);
    }

    [Theory]
    [InlineData("")]
    [InlineData("n")]
    public void DecliningSaveLeavesTheOriginalBytesUnchanged(string response)
    {
        using var temp = new TestDirectory();
        var path = Path.Combine(temp.Path, ".env");
        File.WriteAllText(path, "# original\r\nSPEECH_REGION=koreacentral\r\n");
        var original = File.ReadAllBytes(path);
        var console = new FakeConsole("", "", "", "", "", "eastus", "", "", "", "", "", response);

        Assert.Equal(0, InitCommand.Run([], console, () => new(path)));

        Assert.Equal(original, File.ReadAllBytes(path));
        Assert.Contains("Not saved", console.Output);
        Assert.Single(Directory.GetFiles(temp.Path));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EndOfInputOrCancellationDoesNotCreateAFile(bool cancel)
    {
        using var temp = new TestDirectory();
        var path = Path.Combine(temp.Path, ".env");
        var console = new FakeConsole { Cancel = cancel };

        Assert.Equal(1, InitCommand.Run([], console, () => new(path)));

        Assert.False(File.Exists(path));
        Assert.Contains("Cancelled", console.Output);
        Assert.Empty(Directory.GetFiles(temp.Path));
    }

    [Fact]
    public void ConcurrentChangesAreNotOverwrittenAndTemporaryFilesAreRemoved()
    {
        using var temp = new TestDirectory();
        var path = Path.Combine(temp.Path, ".env");
        File.WriteAllText(path, "SPEECH_REGION=original");
        var console = new FakeConsole("", "", "", "", "", "eastus", "", "", "", "", "", "y")
        {
            BeforeConfirmation = () => File.WriteAllText(path, "SPEECH_REGION=external")
        };

        Assert.Equal(1, InitCommand.Run([], console, () => new(path)));

        Assert.Equal("SPEECH_REGION=external", File.ReadAllText(path));
        Assert.DoesNotContain("Saved configuration", console.Output);
        Assert.NotEmpty(console.Errors);
        Assert.Single(Directory.GetFiles(temp.Path));
    }

    [Theory]
    [InlineData("FOUNDRY_API_KEY='fake-secret\nsecond line'\n")]
    [InlineData("export FOUNDRY_API_KEY=fake-secret\n")]
    public void UnsupportedExistingSyntaxIsNotModifiedOrPrinted(string content)
    {
        using var temp = new TestDirectory();
        var path = Path.Combine(temp.Path, ".env");
        File.WriteAllText(path, content);
        var console = new FakeConsole();

        Assert.Equal(1, InitCommand.Run([], console, () => new(path)));

        Assert.Equal(content, File.ReadAllText(path));
        Assert.DoesNotContain("fake-secret", console.Output + string.Join("", console.Errors));
        Assert.NotEmpty(console.Errors);
    }

    [Fact]
    public void MissingParentDirectoryIsReportedWithoutCreatingIt()
    {
        using var temp = new TestDirectory();
        var path = Path.Combine(temp.Path, "missing", ".env");
        var console = new FakeConsole("", "", "fake-key", "", "", "", "", "", "", "", "", "y");

        Assert.Equal(1, InitCommand.Run([], console, () => new(path)));

        Assert.False(Directory.Exists(Path.GetDirectoryName(path)));
        Assert.DoesNotContain("fake-key", console.Output + string.Join("", console.Errors));
        Assert.NotEmpty(console.Errors);
    }

    [Fact]
    public void EarlierSettingsMoveToTheNewDirectoryWithoutChangingTheOldFile()
    {
        using var temp = new TestDirectory();
        var earlier = Path.Combine(temp.CreateDirectory("foundry-media-mcp"), ".env");
        const string content = "# note\nCUSTOM=kept\nFOUNDRY_ENDPOINT=https://old.example.com\nFOUNDRY_API_KEY=old-secret\n";
        File.WriteAllText(earlier, content);
        var directory = Path.Combine(temp.Path, ".foundry-media");
        InitPaths Resolve() => FoundrySettings.GetInitPaths(null, temp.Path, Path.Combine(temp.Path, "bin"), null);

        var declined = new FakeConsole("", "", "", "", "", "", "", "", "", "", "", "n");
        Assert.Equal(0, InitCommand.Run([], declined, Resolve));
        Assert.False(Directory.Exists(directory));

        var console = new FakeConsole("", "", "", "", "", "koreacentral", "", "", "", "", "", "y");
        Assert.Equal(0, InitCommand.Run([], console, Resolve));

        var saved = Path.Combine(directory, ".env");
        var values = FoundrySettings.ReadEnvFile(saved);
        Assert.Contains("# note", File.ReadAllText(saved));
        Assert.Equal("kept", values["CUSTOM"]);
        Assert.Equal("https://old.example.com", values["FOUNDRY_ENDPOINT"]);
        Assert.Equal("old-secret", values["FOUNDRY_API_KEY"]);
        Assert.Equal("koreacentral", values["SPEECH_REGION"]);
        Assert.Equal(content, File.ReadAllText(earlier));
        Assert.Contains($"Starting from the settings in {earlier}", console.Output);
        Assert.Contains($"{earlier} is no longer needed", console.Output);
        Assert.DoesNotContain("old-secret", console.Output);
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(saved));
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(directory));
        }

        var again = new FakeConsole("", "", "", "", "", "", "", "", "", "", "", "y");
        Assert.Equal(0, InitCommand.Run([], again, Resolve));
        Assert.DoesNotContain("Starting from the settings", again.Output);
        Assert.Equal("koreacentral", FoundrySettings.ReadEnvFile(saved)["SPEECH_REGION"]);
    }

    [Fact]
    public void LinkedConfigurationIsRejectedOnUnix()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var temp = new TestDirectory();
        var target = Path.Combine(temp.Path, "target.env");
        var path = Path.Combine(temp.Path, ".env");
        File.WriteAllText(target, "SPEECH_REGION=original");
        File.CreateSymbolicLink(path, target);
        var console = new FakeConsole();

        Assert.Equal(1, InitCommand.Run([], console, () => new(path)));

        Assert.Equal("SPEECH_REGION=original", File.ReadAllText(target));
        Assert.NotEmpty(console.Errors);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InitProcessRejectsRedirectionAndExtraArgumentsWithoutStartingMcp(bool extraArgument)
    {
        using var temp = new TestDirectory();
        var path = Path.Combine(temp.Path, ".env");
        var executable = Environment.GetEnvironmentVariable("FOUNDRY_MEDIA_MCP_TEST_EXECUTABLE");
        var start = new ProcessStartInfo
        {
            FileName = string.IsNullOrEmpty(executable) ? "dotnet" : executable,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        if (string.IsNullOrEmpty(executable))
        {
            start.ArgumentList.Add(typeof(FoundrySettings).Assembly.Location);
        }

        start.ArgumentList.Add("init");
        if (extraArgument)
        {
            start.ArgumentList.Add("unexpected");
        }

        foreach (var name in new[]
        {
            "FOUNDRY_AUTH_MODE", "FOUNDRY_ENDPOINT", "FOUNDRY_API_KEY", "MAI_IMAGE_DEPLOYMENT",
            "VIDEO_ENDPOINT", "VIDEO_KEY", "FAL_KLING_V3_PRO_DEPLOYMENT", "FAL_LTX_2_5_FAST_DEPLOYMENT",
            "FAL_LTX_2_5_PRO_DEPLOYMENT", "FAL_MINIMAX_H3_MAX_DEPLOYMENT", "FAL_MINIMAX_H3_MAX_TURBO_DEPLOYMENT",
            "SPEECH_ENDPOINT", "SPEECH_REGION", "SPEECH_KEY", "SPEECH_RESOURCE_ID",
            "FOUNDRY_MEDIA_OUTPUT_DIR", "FOUNDRY_MEDIA_INPUT_DIR",
            "AZURE_TENANT_ID", "AZURE_CLIENT_ID", "AZURE_CLIENT_SECRET",
            "AZURE_CLIENT_CERTIFICATE_PATH", "AZURE_CLIENT_CERTIFICATE_PASSWORD",
            "AZURE_CLIENT_SEND_CERTIFICATE_CHAIN"
        })
        {
            start.Environment.Remove(name);
        }

        start.Environment[FoundrySettings.EnvFileVariable] = path;
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Failed to start init.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var error = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);

            Assert.Equal(1, process.ExitCode);
            Assert.Empty(await output);
            Assert.Contains(extraArgument ? "Usage:" : "interactive terminal", await error);
            Assert.False(File.Exists(path));
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(TestContext.Current.CancellationToken);
            }
        }
    }

    private sealed class FakeConsole(params string?[] input) : IInitConsole
    {
        private readonly Queue<string?> input = new(input);
        private readonly List<string> output = [];
        public bool IsInteractive => true;
        public bool Cancel { get; init; }
        public Action? BeforeConfirmation { get; init; }
        public List<bool> SecretReads { get; } = [];
        public List<string> Errors { get; } = [];
        public string Output => string.Join("\n", output);

        public string? ReadLine(bool secret)
        {
            if (Cancel)
            {
                throw new OperationCanceledException();
            }

            SecretReads.Add(secret);
            if (input.Count == 1)
            {
                BeforeConfirmation?.Invoke();
            }

            return input.Count == 0 ? null : input.Dequeue();
        }

        public void WriteLine(string message) => output.Add(message);
        public void WriteError(string message) => Errors.Add(message);
    }
}
