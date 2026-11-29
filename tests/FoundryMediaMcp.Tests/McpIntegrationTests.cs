using System.Text;
using System.Text.Json;
using System.Xml.Linq;

namespace FoundryMediaMcp.Tests;

public sealed class McpIntegrationTests
{
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=");
    private static readonly byte[] Jpeg = [0xff, 0xd8, 0xff, 0xd9];
    private const string FakeKey = "fake-key-123";
    private const string PrivateResponse = "upstream-private-content";

    [Fact]
    public async Task ServerStartsWithoutCredentialsAndAdvertisesTheExactToolContracts()
    {
        using var temp = new TestDirectory();
        await using var client = await McpTestClient.StartAsync(new Dictionary<string, string>
        {
            ["OUTPUT_DIR"] = temp.CreateDirectory("output")
        });

        var tools = (await client.ListToolsAsync()).EnumerateArray()
            .ToDictionary(tool => tool.GetProperty("name").GetString()!, StringComparer.Ordinal);
        Assert.Equal(
            new[] { "edit_image", "generate_image", "list_voices", "speech_to_text", "text_to_speech" },
            tools.Keys.OrderBy(name => name, StringComparer.Ordinal));

        var schemas = new Dictionary<string, (string[] Properties, string[] Required)>
        {
            ["generate_image"] = (["prompt", "width", "height", "transparentBackground", "fileName", "includePreview"], ["prompt"]),
            ["edit_image"] = (["prompt", "imagePaths", "fileName", "includePreview"], ["prompt", "imagePaths"]),
            ["text_to_speech"] = (["text", "voice", "style", "rate", "format", "fileName"], ["text"]),
            ["list_voices"] = (["locale"], []),
            ["speech_to_text"] = (["audioPath", "locale"], ["audioPath"])
        };
        foreach (var (name, expected) in schemas)
        {
            var schema = tools[name].GetProperty("inputSchema");
            Assert.Equal(expected.Properties.OrderBy(value => value, StringComparer.Ordinal),
                schema.GetProperty("properties").EnumerateObject().Select(property => property.Name).OrderBy(value => value, StringComparer.Ordinal));
            var required = schema.TryGetProperty("required", out var value)
                ? value.EnumerateArray().Select(item => item.GetString()!).ToArray()
                : [];
            Assert.Equal(expected.Required.OrderBy(item => item, StringComparer.Ordinal),
                required.OrderBy(item => item, StringComparer.Ordinal));
        }

        foreach (var name in new[] { "generate_image", "edit_image", "text_to_speech" })
        {
            var annotations = tools[name].GetProperty("annotations");
            Assert.False(annotations.GetProperty("destructiveHint").GetBoolean());
            Assert.True(annotations.GetProperty("openWorldHint").GetBoolean());
        }

        foreach (var name in new[] { "list_voices", "speech_to_text" })
        {
            var annotations = tools[name].GetProperty("annotations");
            Assert.True(annotations.GetProperty("readOnlyHint").GetBoolean());
            Assert.True(annotations.GetProperty("openWorldHint").GetBoolean());
        }

        var audioFormat = tools["text_to_speech"].GetProperty("inputSchema").GetProperty("properties").GetProperty("format");
        Assert.Equal(new[] { "Mp3", "Wav" }, audioFormat.GetProperty("enum").EnumerateArray().Select(value => value.GetString()));
        Assert.Equal("Mp3", audioFormat.GetProperty("default").GetString());
        var paths = tools["edit_image"].GetProperty("inputSchema").GetProperty("properties").GetProperty("imagePaths");
        Assert.Equal("array", paths.GetProperty("type").GetString());
        Assert.Equal("string", paths.GetProperty("items").GetProperty("type").GetString());

        var imageError = await client.CallToolAsync("generate_image", new { prompt = "test" });
        Assert.True(IsError(imageError));
        Assert.Contains("FOUNDRY_ENDPOINT", Text(imageError));
        var speechError = await client.CallToolAsync("text_to_speech", new { text = "test" });
        Assert.True(IsError(speechError));
        Assert.Contains("SPEECH_KEY or FOUNDRY_API_KEY", Text(speechError));
    }

    [Fact]
    public async Task ServerReadsConfigurationFromTheEnvFileOverride()
    {
        using var temp = new TestDirectory();
        var envFile = Path.Combine(temp.Path, "server.env");
        File.WriteAllText(envFile, "FOUNDRY_ENDPOINT=https://example.services.ai.azure.com\n");
        await using var client = await McpTestClient.StartAsync(new Dictionary<string, string>
        {
            ["OUTPUT_DIR"] = temp.CreateDirectory("output"),
            ["FOUNDRY_MEDIA_MCP_ENV_FILE"] = envFile
        });

        var error = await client.CallToolAsync("generate_image", new { prompt = "test" });

        Assert.True(IsError(error));
        Assert.Contains("FOUNDRY_API_KEY is not set", Text(error));
    }

    [Fact]
    public async Task AllToolsUseLocalMockWithSafeFilesRetriesAndSanitizedErrors()
    {
        using var temp = new TestDirectory();
        var input = temp.CreateDirectory("input");
        var output = temp.CreateDirectory("output");
        var outside = temp.CreateDirectory("outside");
        var pngPath = Path.Combine(input, "input.png");
        var jpegPath = Path.Combine(input, "photo.jpg");
        var audioPath = Path.Combine(input, "audio.wav");
        var outsidePath = Path.Combine(outside, "outside.png");
        await File.WriteAllBytesAsync(pngPath, Png, TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(jpegPath, Jpeg, TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(audioPath, Encoding.ASCII.GetBytes("RIFF-test-audio"), TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(outsidePath, Png, TestContext.Current.CancellationToken);

        await using var redirectSink = new MockAzureServer(_ => MockResponse.Json("{}"));
        var generationAttempts = 0;
        var editAttempts = 0;
        var transcriptionAttempts = 0;
        var invalidVoices = false;
        await using var mock = new MockAzureServer(request =>
        {
            if (request.Path == "/mai/v1/images/generations")
            {
                using var document = JsonDocument.Parse(request.Body);
                var prompt = document.RootElement.GetProperty("prompt").GetString();
                if (prompt == "unauthorized") return MockResponse.Json(PrivateResponse, 401);
                if (prompt == "malformed-json") return MockResponse.Json(PrivateResponse);
                if (prompt == "invalid-base64") return MockResponse.Json("""{"data":[{"b64_json":"@@@"}]}""");
                if (prompt == "not-png") return MockResponse.Json("""{"data":[{"b64_json":"SGVsbG8="}]}""");
                if (prompt == "truncated-png") return MockResponse.Json("""{"data":[{"b64_json":"iVBORw0KGgo="}]}""");
                if (prompt == "redirect")
                {
                    return MockResponse.Json("{}", 307, new Dictionary<string, string> { ["Location"] = redirectSink.Endpoint });
                }

                if (prompt == "retry" && Interlocked.Increment(ref generationAttempts) == 1) return Limited();
                return ImageResponse();
            }

            if (request.Path == "/mai/v1/images/edits")
            {
                if (Interlocked.Increment(ref editAttempts) == 1) return Limited();
                return ImageResponse();
            }

            if (request.Path == "/tts/cognitiveservices/v1")
            {
                if (request.Text.Contains("empty-audio", StringComparison.Ordinal))
                    return new MockResponse(200, [], "application/octet-stream");
                var format = request.Headers["X-Microsoft-OutputFormat"];
                var audio = format.StartsWith("riff-", StringComparison.Ordinal) ? "RIFF-fake-wav" : "ID3-fake-mp3";
                return new MockResponse(200, Encoding.ASCII.GetBytes(audio), "application/octet-stream");
            }

            if (request.Path == "/tts/cognitiveservices/voices/list")
            {
                if (invalidVoices) return MockResponse.Json("null");
                return MockResponse.Json("""
                    [{"ShortName":"ko-KR-SunHiNeural","Locale":"ko-KR","Gender":"Female","VoiceType":"Neural"},
                     {"ShortName":"ko-KR-InJoonNeural","Locale":"ko-KR","Gender":"Male","VoiceType":"Neural","StyleList":["sad"]},
                     {"ShortName":"en-US-AvaNeural","Locale":"en-US","Gender":"Female","VoiceType":"Neural"}]
                    """);
            }

            if (request.Path.StartsWith("/speechtotext/transcriptions:transcribe?", StringComparison.Ordinal))
            {
                if (request.Text.Contains("\"locales\":[\"empty\"]", StringComparison.Ordinal))
                    return MockResponse.Json("""{"durationMilliseconds":1,"combinedPhrases":[]}""");
                if (request.Text.Contains("\"locales\":[\"broken\"]", StringComparison.Ordinal))
                    return MockResponse.Json("""{"durationMilliseconds":1}""");
                if (Interlocked.Increment(ref transcriptionAttempts) == 1) return Limited();
                return MockResponse.Json("""{"durationMilliseconds":1234,"combinedPhrases":[{"text":"안녕하세요, 테스트입니다."}]}""");
            }

            return MockResponse.Json("{}", 404);
        });

        await using var client = await McpTestClient.StartAsync(new Dictionary<string, string>
        {
            ["FOUNDRY_ENDPOINT"] = mock.Endpoint,
            ["FOUNDRY_API_KEY"] = FakeKey,
            ["SPEECH_ENDPOINT"] = mock.Endpoint,
            ["INPUT_ROOT"] = input,
            ["OUTPUT_DIR"] = output
        });

        var generated = await client.CallToolAsync("generate_image", new
        {
            prompt = "retry", width = 768, height = 768, transparentBackground = true,
            fileName = @"..\..\image", includePreview = true
        });
        Assert.False(IsError(generated), Text(generated));
        Assert.Equal(Path.Combine(output, "image.png"), SavedPath(generated, "Saved image: "));
        Assert.Equal(Png, await File.ReadAllBytesAsync(Path.Combine(output, "image.png"), TestContext.Current.CancellationToken));
        var blocks = generated.GetProperty("content").EnumerateArray().ToArray();
        Assert.Equal(2, blocks.Length);
        Assert.Equal("image", blocks[1].GetProperty("type").GetString());
        Assert.Equal("image/png", blocks[1].GetProperty("mimeType").GetString());
        Assert.Equal(Png, Convert.FromBase64String(blocks[1].GetProperty("data").GetString()!));

        var generationRequests = mock.Requests.Where(request => request.Path == "/mai/v1/images/generations").ToArray();
        Assert.Equal(2, generationRequests.Length);
        Assert.Equal(generationRequests[0].Text, generationRequests[1].Text);
        using (var body = JsonDocument.Parse(generationRequests[0].Body))
        {
            Assert.Equal(768, body.RootElement.GetProperty("width").GetInt32());
            Assert.Equal(768, body.RootElement.GetProperty("height").GetInt32());
            Assert.Equal("transparent", body.RootElement.GetProperty("background").GetString());
            Assert.Equal("MAI-Image-2.7", body.RootElement.GetProperty("model").GetString());
        }

        var second = await client.CallToolAsync("generate_image", new { prompt = "default", fileName = "image" });
        Assert.False(IsError(second), Text(second));
        Assert.Single(second.GetProperty("content").EnumerateArray());
        Assert.Equal(Path.Combine(output, "image-1.png"), SavedPath(second, "Saved image: "));
        Assert.Equal(Png, await File.ReadAllBytesAsync(Path.Combine(output, "image.png"), TestContext.Current.CancellationToken));
        using (var body = JsonDocument.Parse(mock.Requests.Last(request => request.Path == "/mai/v1/images/generations").Body))
        {
            Assert.Equal(1024, body.RootElement.GetProperty("width").GetInt32());
            Assert.Equal(1024, body.RootElement.GetProperty("height").GetInt32());
            Assert.False(body.RootElement.TryGetProperty("background", out _));
        }

        Assert.True(IsError(await client.CallToolAsync("generate_image", new { prompt = "small", width = 767 })));
        Assert.True(IsError(await client.CallToolAsync("generate_image", new { prompt = "small", height = 767 })));
        Assert.True(IsError(await client.CallToolAsync("generate_image", new { prompt = " " })));
        var requestCount = mock.Requests.Count;
        Assert.True(IsError(await client.CallToolAsync("generate_image", new { prompt = "invalid filename", fileName = "CON" })));
        Assert.Equal(requestCount, mock.Requests.Count);
        foreach (var prompt in new[] { "unauthorized", "malformed-json", "invalid-base64", "not-png", "truncated-png", "redirect" })
        {
            var error = await client.CallToolAsync("generate_image", new { prompt });
            Assert.True(IsError(error));
            Assert.DoesNotContain(PrivateResponse, Text(error));
            Assert.DoesNotContain(FakeKey, Text(error));
        }
        Assert.Empty(redirectSink.Requests);

        var edited = await client.CallToolAsync("edit_image", new
        {
            prompt = "combine", imagePaths = new[] { pngPath, jpegPath }, fileName = "edited"
        });
        Assert.False(IsError(edited), Text(edited));
        Assert.Equal(Png, await File.ReadAllBytesAsync(SavedPath(edited, "Saved image: "), TestContext.Current.CancellationToken));
        var editRequests = mock.Requests.Where(request => request.Path == "/mai/v1/images/edits").ToArray();
        Assert.Equal(2, editRequests.Length);
        foreach (var request in editRequests)
        {
            Assert.Contains("multipart/form-data", request.Headers["Content-Type"]);
            var body = Encoding.Latin1.GetString(request.Body);
            Assert.Contains("name=model", body);
            Assert.Contains("name=prompt", body);
            Assert.Contains("filename=input.png", body);
            Assert.Contains("filename=photo.jpg", body);
            Assert.Contains("Content-Type: image/png", body);
            Assert.Contains("Content-Type: image/jpeg", body);
            Assert.Contains(Encoding.Latin1.GetString(Png), body);
            Assert.Contains(Encoding.Latin1.GetString(Jpeg), body);
        }

        var fiveImages = await client.CallToolAsync("edit_image", new
        {
            prompt = "five", imagePaths = Enumerable.Repeat(pngPath, 5).ToArray()
        });
        Assert.False(IsError(fiveImages), Text(fiveImages));
        var lastEdit = mock.Requests.Last(request => request.Path == "/mai/v1/images/edits");
        Assert.Equal(5, CountOccurrences(Encoding.Latin1.GetString(lastEdit.Body), "name=image;"));
        Assert.True(IsError(await client.CallToolAsync("edit_image", new { prompt = "none", imagePaths = Array.Empty<string>() })));
        Assert.True(IsError(await client.CallToolAsync("edit_image", new { prompt = "six", imagePaths = Enumerable.Repeat(pngPath, 6).ToArray() })));
        Assert.True(IsError(await client.CallToolAsync("edit_image", new { prompt = "outside", imagePaths = new[] { outsidePath } })));

        const string spokenText = "안녕하세요 <테스트> & \"따옴표\"";
        var mp3 = await client.CallToolAsync("text_to_speech", new
        {
            text = spokenText, voice = "ko-KR-InJoonNeural", style = "sad", rate = "-10%", fileName = "voice"
        });
        Assert.False(IsError(mp3), Text(mp3));
        Assert.Equal("ID3-fake-mp3", await File.ReadAllTextAsync(SavedPath(mp3, "Saved audio: "), TestContext.Current.CancellationToken));
        var wav = await client.CallToolAsync("text_to_speech", new { text = "wav", format = "Wav", fileName = "voice" });
        Assert.False(IsError(wav), Text(wav));
        var wavPath = SavedPath(wav, "Saved audio: ");
        Assert.Equal("RIFF-fake-wav", await File.ReadAllTextAsync(wavPath, TestContext.Current.CancellationToken));
        Assert.EndsWith(".wav", wavPath);
        var ttsRequests = mock.Requests.Where(request => request.Path == "/tts/cognitiveservices/v1").ToArray();
        Assert.Equal("audio-24khz-160kbitrate-mono-mp3", ttsRequests[0].Headers["X-Microsoft-OutputFormat"]);
        Assert.Equal("riff-24khz-16bit-mono-pcm", ttsRequests[1].Headers["X-Microsoft-OutputFormat"]);
        var ssml = XDocument.Parse(ttsRequests[0].Text);
        XNamespace synthesis = "http://www.w3.org/2001/10/synthesis";
        XNamespace mstts = "https://www.w3.org/2001/mstts";
        Assert.Equal(spokenText, ssml.Descendants(synthesis + "voice").Single().Value);
        Assert.Equal("sad", ssml.Descendants(mstts + "express-as").Single().Attribute("style")?.Value);
        Assert.Equal("-10%", ssml.Descendants(synthesis + "prosody").Single().Attribute("rate")?.Value);
        Assert.Contains("foundry-media-mcp/", ttsRequests[0].Headers["User-Agent"]);
        Assert.True(IsError(await client.CallToolAsync("text_to_speech", new { text = "bad format", format = "Ogg" })));
        var emptyAudio = await client.CallToolAsync("text_to_speech", new { text = "empty-audio", fileName = "empty-audio" });
        Assert.True(IsError(emptyAudio));
        Assert.False(File.Exists(Path.Combine(output, "empty-audio.mp3")));

        var voices = await client.CallToolAsync("list_voices", new { });
        Assert.False(IsError(voices), Text(voices));
        Assert.Contains("ko-KR-SunHiNeural", Text(voices));
        Assert.Contains("styles: sad", Text(voices));
        Assert.DoesNotContain("en-US-AvaNeural", Text(voices));
        var noVoices = await client.CallToolAsync("list_voices", new { locale = "zz-ZZ" });
        Assert.Contains("No voices found", Text(noVoices));
        invalidVoices = true;
        var malformedVoices = await client.CallToolAsync("list_voices", new { });
        Assert.True(IsError(malformedVoices));
        Assert.Contains("invalid voice list", Text(malformedVoices));

        var transcription = await client.CallToolAsync("speech_to_text", new { audioPath });
        Assert.False(IsError(transcription), Text(transcription));
        Assert.Equal("안녕하세요, 테스트입니다.", Text(transcription));
        var transcriptionRequests = mock.Requests.Where(request =>
            request.Path.StartsWith("/speechtotext/transcriptions:transcribe?", StringComparison.Ordinal)).ToArray();
        Assert.Equal(2, transcriptionRequests.Length);
        foreach (var request in transcriptionRequests)
        {
            Assert.Contains("api-version=2025-10-15", request.Path);
            Assert.Contains("name=audio", request.Text);
            Assert.Contains("name=definition", request.Text);
            Assert.Contains("\"locales\":[\"ko-KR\"]", request.Text);
            Assert.Contains("RIFF-test-audio", request.Text);
        }

        var empty = await client.CallToolAsync("speech_to_text", new { audioPath = wavPath, locale = "empty" });
        Assert.False(IsError(empty), Text(empty));
        Assert.Equal("(no speech recognized)", Text(empty));
        var malformed = await client.CallToolAsync("speech_to_text", new { audioPath, locale = "broken" });
        Assert.True(IsError(malformed));
        Assert.Contains("invalid response", Text(malformed));

        var stderr = await client.StopAsync();
        Assert.DoesNotContain(FakeKey, stderr);
        Assert.DoesNotContain(PrivateResponse, stderr);
        Assert.DoesNotContain(spokenText, stderr);
    }

    [Fact]
    public async Task McpCancellationStopsAWaitingRetry()
    {
        using var temp = new TestDirectory();
        var received = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var mock = new MockAzureServer(_ =>
        {
            received.TrySetResult();
            return MockResponse.Json("{}", 429, new Dictionary<string, string> { ["Retry-After"] = "1" });
        });
        await using var client = await McpTestClient.StartAsync(new Dictionary<string, string>
        {
            ["FOUNDRY_ENDPOINT"] = mock.Endpoint,
            ["FOUNDRY_API_KEY"] = FakeKey,
            ["OUTPUT_DIR"] = temp.CreateDirectory("output")
        });

        using var stopWaiting = new CancellationTokenSource();
        var pending = client.BeginToolCallAsync("generate_image", new { prompt = "cancel" }, stopWaiting.Token);
        var id = client.LastRequestId;
        await received.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await client.CancelAsync(id);
        await Task.Delay(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        Assert.Single(mock.Requests);
        if (pending.IsCompleted)
        {
            var response = await pending;
            Assert.True(response.TryGetProperty("error", out _)
                || (response.TryGetProperty("result", out var result) && IsError(result)), response.ToString());
        }
        else
        {
            stopWaiting.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        }

        Assert.Equal(5, (await client.ListToolsAsync()).GetArrayLength());
    }

    private static MockResponse Limited() =>
        MockResponse.Json("{}", 429, new Dictionary<string, string> { ["Retry-After"] = "0" });

    private static MockResponse ImageResponse() =>
        MockResponse.Json($$"""{"data":[{"b64_json":"{{Convert.ToBase64String(Png)}}"}]}""");

    private static bool IsError(JsonElement result) =>
        result.TryGetProperty("isError", out var error) && error.GetBoolean();

    private static string Text(JsonElement result) =>
        result.GetProperty("content")[0].GetProperty("text").GetString()!;

    private static string SavedPath(JsonElement result, string prefix)
    {
        var text = Text(result);
        Assert.StartsWith(prefix, text);
        var end = text.LastIndexOf(" (", StringComparison.Ordinal);
        Assert.True(end > prefix.Length, text);
        return text[prefix.Length..end];
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        for (var index = 0; (index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0; index += value.Length)
        {
            count++;
        }

        return count;
    }
}
