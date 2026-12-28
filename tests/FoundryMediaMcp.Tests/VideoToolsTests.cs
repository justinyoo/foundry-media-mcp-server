using System.Text.Json;
using ModelContextProtocol;

namespace FoundryMediaMcp.Tests;

public sealed class VideoToolsTests
{
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=");
    private static readonly byte[] Mp4 = [0, 0, 0, 24, .. "ftypisom"u8, .. Enumerable.Range(0, 100_000).Select(i => (byte)i)];
    private const string FakeKey = "fake-video-key-123";
    private const string FoundryKey = "fake-foundry-key-456";
    private const string Private = "private-upstream-detail";
    private const string RequestId = "7d76721c-5425-46f0-81b8-5aa41eded240";

    [Fact]
    public async Task VideoJobIsSubmittedPolledAndDownloadedWithTheVideoKey()
    {
        using var temp = new TestDirectory();
        var input = temp.CreateDirectory("input");
        var output = temp.CreateDirectory("output");
        var imagePath = Path.Combine(input, "start.png");
        await File.WriteAllBytesAsync(imagePath, Png, TestContext.Current.CancellationToken);

        var submissions = 0;
        var polls = 0;
        MockAzureServer? server = null;
        await using var mock = server = new MockAzureServer(request => request switch
        {
            { Method: "POST", Path: "/providers/falai/v1/kling/v3/pro/image-to-video" } =>
                Interlocked.Increment(ref submissions) == 1
                    ? MockResponse.Json("{}", 429, new Dictionary<string, string> { ["Retry-After"] = "0" })
                    : Job("IN_QUEUE", ",\"status_url\":\"https://attacker.example/status\""),
            { Path: $"/providers/falai/v1/kling/v3/pro/requests/{RequestId}/status" } =>
                Interlocked.Increment(ref polls) switch
                {
                    1 => Job("IN_QUEUE", ",\"queue_position\":2"),
                    2 => Job("IN_PROGRESS", ",\"logs\":null"),
                    _ => Job("COMPLETED")
                },
            { Path: $"/providers/falai/v1/kling/v3/pro/requests/{RequestId}" } =>
                Result($"{server!.Endpoint}providers/falai/v1/assets/a/b"),
            { Path: "/providers/falai/v1/assets/a/b" } => new MockResponse(200, Mp4, "video/mp4"),
            _ => MockResponse.Json("{}", 404)
        });
        await using var client = await McpTestClient.StartAsync(new Dictionary<string, string>
        {
            ["FOUNDRY_ENDPOINT"] = "https://foundry.invalid",
            ["FOUNDRY_API_KEY"] = FoundryKey,
            ["VIDEO_ENDPOINT"] = mock.Endpoint,
            ["VIDEO_KEY"] = FakeKey,
            ["FAL_KLING_V3_PRO_DEPLOYMENT"] = "my-kling",
            ["FOUNDRY_MEDIA_INPUT_DIR"] = input,
            ["FOUNDRY_MEDIA_OUTPUT_DIR"] = output
        });

        var submitted = await client.CallToolAsync("generate_video", new
        {
            prompt = "a paper boat", model = "KlingV3Pro", imagePath, durationSeconds = 3, generateAudio = false
        });
        Assert.False(IsError(submitted), Text(submitted));
        const string jobId = $"kling-v3-pro:{RequestId}";
        Assert.Contains($"Job ID: {jobId}\nStatus: IN_QUEUE", Text(submitted));
        Assert.Equal(2, submissions);
        using (var body = JsonDocument.Parse(mock.Requests.Last(request => request.Method == "POST").Body))
        {
            Assert.Equal("my-kling", body.RootElement.GetProperty("model").GetString());
            Assert.Equal("3", body.RootElement.GetProperty("duration").GetString());
            Assert.False(body.RootElement.GetProperty("generate_audio").GetBoolean());
            Assert.Equal($"data:image/png;base64,{Convert.ToBase64String(Png)}",
                body.RootElement.GetProperty("start_image_url").GetString());
        }

        Assert.Contains("Queue position: 2", Text(await client.CallToolAsync("get_video_status", new { jobId })));
        var early = await client.CallToolAsync("download_video", new { jobId, fileName = "clip" });
        Assert.True(IsError(early));
        Assert.Contains("IN_PROGRESS", Text(early));
        Assert.Contains("Status: COMPLETED", Text(await client.CallToolAsync("get_video_status", new { jobId })));

        foreach (var expected in new[] { "clip.mp4", "clip-1.mp4" })
        {
            var saved = await client.CallToolAsync("download_video", new { jobId, fileName = @"..\..\clip" });
            Assert.False(IsError(saved), Text(saved));
            Assert.StartsWith($"Saved video: {Path.Combine(output, expected)} (", Text(saved));
            Assert.Equal(Mp4, await File.ReadAllBytesAsync(Path.Combine(output, expected), TestContext.Current.CancellationToken));
        }

        Assert.All(mock.Requests, request =>
        {
            Assert.Equal(FakeKey, request.Headers["api-key"]);
            Assert.False(request.Headers.ContainsKey("Authorization"));
        });
        var stderr = await client.StopAsync();
        Assert.DoesNotContain(FakeKey, stderr);
        Assert.DoesNotContain("a paper boat", stderr);
    }

    [Fact]
    public async Task DownloadFollowsRedirectsWithoutSendingCredentialsToAnotherOrigin()
    {
        using var temp = new TestDirectory();
        var output = temp.CreateDirectory("output");
        await using var storage = new MockAzureServer(_ => new MockResponse(200, Mp4, "video/mp4"));
        MockAzureServer? server = null;
        await using var mock = server = new MockAzureServer(request => request.Path switch
        {
            _ when request.Path.EndsWith("/status", StringComparison.Ordinal) => Job("COMPLETED"),
            "/asset" => MockResponse.Json("{}", 302, new Dictionary<string, string> { ["Location"] = "/moved" }),
            "/moved" => MockResponse.Json("{}", 307, new Dictionary<string, string> { ["Location"] = $"{storage.Endpoint}file" }),
            "/providers/falai/v1/lightricks/ltx-2.5/requests/direct" => Result($"{storage.Endpoint}direct"),
            "/providers/falai/v1/lightricks/ltx-2.5/requests/not-video" => Result($"{server!.Endpoint}not-video"),
            "/not-video" => MockResponse.Json(Private),
            _ => Result($"{server!.Endpoint}asset")
        });
        await using var client = await StartAsync(mock, output);

        foreach (var id in new[] { "redirected", "direct" })
        {
            var saved = await client.CallToolAsync("download_video", new { jobId = $"ltx-2.5:{id}", fileName = id });
            Assert.False(IsError(saved), Text(saved));
        }

        Assert.Equal(["/file", "/direct"], storage.Requests.Select(request => request.Path));
        Assert.All(storage.Requests, request =>
        {
            Assert.False(request.Headers.ContainsKey("api-key"));
            Assert.False(request.Headers.ContainsKey("Authorization"));
        });
        Assert.Equal(FakeKey, mock.Requests.Single(request => request.Path == "/moved").Headers["api-key"]);

        var invalid = await client.CallToolAsync("download_video", new { jobId = "ltx-2.5:not-video", fileName = "invalid" });
        Assert.True(IsError(invalid));
        Assert.Contains("did not return an MP4", Text(invalid));
        Assert.DoesNotContain(Private, Text(invalid));
        Assert.Equal(2, Directory.GetFiles(output).Length);
    }

    [Fact]
    public async Task FailuresAreExplainedWithoutExposingServiceDetails()
    {
        using var temp = new TestDirectory();
        var output = temp.CreateDirectory("output");
        var outsideImage = Path.Combine(temp.CreateDirectory("outside"), "outside.png");
        await File.WriteAllBytesAsync(outsideImage, Png, TestContext.Current.CancellationToken);
        await using var mock = new MockAzureServer(request =>
        {
            if (request.Method == "POST")
            {
                using var body = JsonDocument.Parse(request.Body);
                return body.RootElement.GetProperty("prompt").GetString() switch
                {
                    "schema" => MockResponse.Json($$"""{"detail":"{{Private}}","error_type":"schema_validation_error"}""", 400),
                    "blocked" => MockResponse.Json($$"""{"detail":[{"type":"content_policy_violation","msg":"{{Private}}"}]}""", 422),
                    "gateway" => MockResponse.Json($$$"""{"error":{"code":"wrong_deployment_name","message":"{{{Private}}}"}}""", 400),
                    "unauthorized" => MockResponse.Json(Private, 401),
                    "no-id" => MockResponse.Json("""{"request_id":"../../secret","status":"IN_QUEUE"}"""),
                    "limited" => MockResponse.Json("{}", 429, new Dictionary<string, string> { ["Retry-After"] = "0" }),
                    _ => MockResponse.Json(Private, 500)
                };
            }

            return request.Path.Split('/')[^2] switch
            {
                "too-small" => Job("COMPLETED", $",\"error\":\"{Private}\",\"error_type\":\"image_too_small\""),
                "unknown-error" => Job("COMPLETED", $",\"error\":\"{Private}\",\"error_type\":\"{Private}\""),
                "odd-status" => Job(Private),
                _ => MockResponse.Json($$"""{"detail":"{{Private}}"}""", 404)
            };
        });
        await using var client = await StartAsync(mock, output);

        async Task ExpectErrorAsync(string tool, object arguments, string expected)
        {
            var error = await client.CallToolAsync(tool, arguments);
            Assert.True(IsError(error), Text(error));
            Assert.Contains(expected, Text(error));
            Assert.DoesNotContain(Private, Text(error));
            Assert.DoesNotContain(FakeKey, Text(error));
        }

        await ExpectErrorAsync("generate_video", new { prompt = "schema", model = "Ltx25Fast" }, "request parameters");
        await ExpectErrorAsync("generate_video", new { prompt = "blocked", model = "Ltx25Fast" }, "safety check");
        await ExpectErrorAsync("generate_video", new { prompt = "gateway", model = "Ltx25Fast" }, "deployment name");
        await ExpectErrorAsync("generate_video", new { prompt = "unauthorized", model = "Ltx25Fast" }, "API key");
        await ExpectErrorAsync("generate_video", new { prompt = "no-id", model = "Ltx25Fast" }, "valid job ID");
        await ExpectErrorAsync("generate_video", new { prompt = "server", model = "Ltx25Fast" }, "HTTP 500");
        Assert.Equal(6, mock.Requests.Count);
        await ExpectErrorAsync("generate_video", new { prompt = "limited", model = "Ltx25Fast" }, "Rate limit");
        Assert.Equal(9, mock.Requests.Count);

        foreach (var (id, reason) in new[] { ("too-small", "too small"), ("unknown-error", "recognized reason") })
        {
            var jobId = $"minimax-h3-max-turbo:{id}";
            var status = await client.CallToolAsync("get_video_status", new { jobId });
            Assert.False(IsError(status), Text(status));
            Assert.Contains("Status: FAILED", Text(status));
            Assert.Contains(reason, Text(status));
            Assert.DoesNotContain(Private, Text(status));
            await ExpectErrorAsync("download_video", new { jobId }, reason);
        }

        await ExpectErrorAsync("get_video_status", new { jobId = "ltx-2.5:odd-status" }, "unrecognized");
        await ExpectErrorAsync("get_video_status", new { jobId = "ltx-2.5:missing" }, "Check the job ID");

        var requests = mock.Requests.Count;
        foreach (var jobId in new[] { "", RequestId, "sora:abc", "ltx-2.5:", "ltx-2.5:../../openai", "ltx-2.5:a?b=c" })
        {
            await ExpectErrorAsync("get_video_status", new { jobId }, "job ID is invalid");
        }

        await ExpectErrorAsync("generate_video",
            new { prompt = "outside", model = "Ltx25Fast", imagePath = outsideImage }, "FOUNDRY_MEDIA_INPUT_DIR or FOUNDRY_MEDIA_OUTPUT_DIR");
        await ExpectErrorAsync("download_video", new { jobId = "ltx-2.5:abc", fileName = "CON" }, "file name");
        Assert.Equal(requests, mock.Requests.Count);
        Assert.Empty(Directory.GetFiles(output));
        Assert.DoesNotContain(Private, await client.StopAsync());
    }

    [Fact]
    public async Task UnusableOutputFolderIsReportedBeforeTheJobIsBilled()
    {
        using var temp = new TestDirectory();
        var file = Path.Combine(temp.Path, "not-a-folder");
        await File.WriteAllTextAsync(file, "", TestContext.Current.CancellationToken);
        await using var mock = new MockAzureServer(_ => Job("IN_QUEUE"));
        foreach (var output in new[] { "relative/folder", file })
        {
            await using var client = await StartAsync(mock, output);

            var error = await client.CallToolAsync("generate_video", new { prompt = "boat", model = "Ltx25Fast" });

            Assert.True(IsError(error));
            Assert.Contains("FOUNDRY_MEDIA_OUTPUT_DIR", Text(error));
        }

        Assert.Empty(mock.Requests);

        var usable = Path.Combine(temp.Path, "new", "folder");
        await using var working = await StartAsync(mock, usable);
        var submitted = await working.CallToolAsync("generate_video", new { prompt = "boat", model = "Ltx25Fast" });
        Assert.False(IsError(submitted), Text(submitted));
        Assert.Empty(Directory.GetFileSystemEntries(usable));
    }

    [Theory]
    [InlineData(nameof(VideoModel.KlingV3Pro), "\"5\"", "start_image_url", false)]
    [InlineData(nameof(VideoModel.Ltx25Fast), "6", "image_url", false)]
    [InlineData(nameof(VideoModel.Ltx25Pro), "6", "image_url", false)]
    [InlineData(nameof(VideoModel.MiniMaxH3Max), "5", "image_url", true)]
    [InlineData(nameof(VideoModel.MiniMaxH3MaxTurbo), "5", "image_url", true)]
    public void RequestBodyMatchesEachModelFamily(string model, string duration, string imageField, bool expandsPrompt)
    {
        var spec = VideoModelSpec.Get(Enum.Parse<VideoModel>(model));

        var text = Serialize(spec.CreateRequest("deployment", "prompt", null, null, null, "9:16", null));
        Assert.Equal(expandsPrompt ? ["model", "prompt", "duration", "aspect_ratio", "prompt_expansion_mode"]
            : ["model", "prompt", "duration", "aspect_ratio"], text.EnumerateObject().Select(property => property.Name));
        Assert.Equal(duration, text.GetProperty("duration").GetRawText());

        var image = Serialize(spec.CreateRequest("deployment", "prompt", "data:image/png;base64,AA==", null, null, null, null));
        Assert.Equal("data:image/png;base64,AA==", image.GetProperty(imageField).GetString());
    }

    [Theory]
    [InlineData(nameof(VideoModel.KlingV3Pro), false, 2, null, null, null, "durationSeconds")]
    [InlineData(nameof(VideoModel.KlingV3Pro), false, null, "1080p", null, null, "Omit resolution")]
    [InlineData(nameof(VideoModel.KlingV3Pro), true, null, null, "16:9", null, "Omit aspectRatio")]
    [InlineData(nameof(VideoModel.Ltx25Pro), false, 12, null, null, null, "durationSeconds")]
    [InlineData(nameof(VideoModel.Ltx25Pro), false, null, "2160p", null, null, "resolution")]
    [InlineData(nameof(VideoModel.Ltx25Fast), false, 12, "2160P", null, null, "up to 10 seconds")]
    [InlineData(nameof(VideoModel.Ltx25Fast), false, null, null, "auto", null, "aspectRatio")]
    [InlineData(nameof(VideoModel.MiniMaxH3Max), false, 16, null, null, null, "durationSeconds")]
    [InlineData(nameof(VideoModel.MiniMaxH3MaxTurbo), false, null, null, null, false, "always adds sound")]
    public void UnsupportedOptionsAreRejectedBeforeSending(
        string model, bool hasImage, int? duration, string? resolution, string? aspectRatio, bool? audio, string expected)
    {
        var error = Assert.Throws<McpException>(() => VideoModelSpec.Get(Enum.Parse<VideoModel>(model)).CreateRequest(
            "deployment", "prompt", hasImage ? "data:" : null, duration, resolution, aspectRatio, audio));

        Assert.Contains(expected, error.Message);
    }

    private static JsonElement Serialize(VideoGenerationRequest request) =>
        JsonSerializer.SerializeToElement(request, VideoJson.Default.VideoGenerationRequest);

    private static Task<McpTestClient> StartAsync(MockAzureServer mock, string output) =>
        McpTestClient.StartAsync(new Dictionary<string, string>
        {
            ["FOUNDRY_ENDPOINT"] = mock.Endpoint,
            ["FOUNDRY_API_KEY"] = FakeKey,
            ["FOUNDRY_MEDIA_OUTPUT_DIR"] = output
        });

    private static MockResponse Job(string status, string extra = "") =>
        MockResponse.Json($$"""{"request_id":"{{RequestId}}","status":"{{status}}"{{extra}}}""");

    private static MockResponse Result(string url) =>
        MockResponse.Json($$$"""{"video":{"url":"{{{url}}}"}}""");

    private static bool IsError(JsonElement result) =>
        result.TryGetProperty("isError", out var error) && error.GetBoolean();

    private static string Text(JsonElement result) =>
        result.GetProperty("content")[0].GetProperty("text").GetString()!;
}
