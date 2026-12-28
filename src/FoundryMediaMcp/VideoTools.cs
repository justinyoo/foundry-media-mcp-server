using System.ComponentModel;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace FoundryMediaMcp;

[McpServerToolType]
internal sealed class VideoTools(ApiHttp http, FoundrySettings settings, FileStore files)
{
    private const string Service = "Foundry video";
    private const int ImageLimitBytes = 10_000_000;

    [McpServerTool(Name = "generate_video", Destructive = false, OpenWorld = true)]
    [Description("Starts a text-to-video or image-to-video job on a fal model in Microsoft Foundry and returns a job ID. Every call starts a new billable job. Prompts and images are sent to fal, outside Microsoft.")]
    public async Task<string> GenerateVideo(
        [Description("Description of the subject, action, camera, and sound.")] string prompt,
        [Description("Deployed video model.")] VideoModel model,
        [Description("Optional absolute path of a PNG or JPEG image to use as the first frame. Up to 10 MB.")] string? imagePath = null,
        [Description("Length in seconds. Kling: 3-15, default 5. LTX Fast: even numbers 6-20, LTX Pro: 6, 8, or 10, default 6. MiniMax: 1-15, default 5.")] int? durationSeconds = null,
        [Description("LTX Fast: 720p, 1080p, 1440p, 2160p. LTX Pro: 720p, 1080p. MiniMax: 480P, 768P, 1080P. Not available for Kling.")] string? resolution = null,
        [Description("Such as 16:9 or 9:16. With an image, only LTX accepts it.")] string? aspectRatio = null,
        [Description("Set to false for a silent video. MiniMax always adds sound.")] bool? generateAudio = null,
        CancellationToken cancellationToken = default)
    {
        var spec = VideoModelSpec.Get(model);
        // download_video saves the file later, but a bad folder must be found before the job is billed.
        files.ValidateOutput(fileName: null, "video");
        var image = string.IsNullOrWhiteSpace(imagePath) ? null : await ReadImageAsync(imagePath, cancellationToken);
        var deployment = settings.VideoDeployments.GetValueOrDefault(model, spec.DefaultDeployment);
        var body = spec.CreateRequest(deployment, prompt, image, durationSeconds, resolution, aspectRatio, generateAudio);
        var (endpoint, auth) = settings.RequireVideo();
        var uri = spec.Family.CreateUri(endpoint, image is null ? spec.TextRoute : spec.ImageRoute);

        using var response = await http.SendAsync(() => new HttpRequestMessage(HttpMethod.Post, uri)
        {
            Content = JsonContent.Create(body, VideoJson.Default.VideoGenerationRequest)
        }, auth, Service, cancellationToken, DescribeErrorAsync);
        var job = await ReadJsonAsync(response, VideoJson.Default.VideoJob, cancellationToken);
        if (!VideoFamily.IsRequestId(job?.RequestId))
        {
            throw new McpException(
                "The video service accepted the request but did not return a valid job ID. The job may still run and be billed.");
        }

        var jobId = spec.Family.CreateJobId(job!.RequestId!);
        return $"Job ID: {jobId}\nStatus: {ReadStatus(job)}\nCheck it with get_video_status, then save it with download_video.";
    }

    [McpServerTool(Name = "get_video_status", ReadOnly = true, OpenWorld = true)]
    [Description("Checks a video job. Generation usually takes 1-5 minutes, so wait at least 10 seconds between checks.")]
    public async Task<string> GetVideoStatus(
        [Description("Job ID returned by generate_video.")] string jobId,
        CancellationToken cancellationToken = default)
    {
        var (family, requestId) = VideoFamily.ParseJobId(jobId);
        var (endpoint, auth) = settings.RequireVideo();
        var job = await GetJobAsync(endpoint, auth, family, requestId, cancellationToken);
        var status = ReadStatus(job);
        var detail = status switch
        {
            VideoStatus.Completed => "\nSave it with download_video.",
            VideoStatus.Failed => $"\nReason: {DescribeCode(job.ErrorType) ?? UnknownFailure}",
            VideoStatus.InQueue when job.QueuePosition is { } position => $"\nQueue position: {position}",
            _ => ""
        };
        return $"Job ID: {family.CreateJobId(requestId)}\nStatus: {status}{detail}";
    }

    [McpServerTool(Name = "download_video", Destructive = false, OpenWorld = true)]
    [Description("Saves the MP4 of a completed video job in FOUNDRY_MEDIA_OUTPUT_DIR. Returns the saved file path.")]
    public async Task<string> DownloadVideo(
        [Description("Job ID returned by generate_video.")] string jobId,
        [Description("Optional file name without folder or extension.")] string? fileName = null,
        CancellationToken cancellationToken = default)
    {
        var (family, requestId) = VideoFamily.ParseJobId(jobId);
        files.ValidateOutput(fileName, "video");
        var (endpoint, auth) = settings.RequireVideo();
        var job = await GetJobAsync(endpoint, auth, family, requestId, cancellationToken);
        var status = ReadStatus(job);
        if (status == VideoStatus.Failed)
        {
            throw new McpException($"The video job failed. {DescribeCode(job.ErrorType) ?? UnknownFailure}");
        }

        if (status != VideoStatus.Completed)
        {
            throw new McpException($"The video is not ready yet (status: {status}). Check get_video_status and try again.");
        }

        using var response = await http.SendAsync(
            () => new HttpRequestMessage(HttpMethod.Get, family.CreateUri(endpoint, $"requests/{requestId}")),
            auth, Service, cancellationToken, DescribeJobErrorAsync);
        var result = await ReadJsonAsync(response, VideoJson.Default.VideoResult, cancellationToken);
        if (!Uri.TryCreate(result?.Video?.Url, UriKind.Absolute, out var source))
        {
            throw new McpException("The video service did not return a download URL.");
        }

        var (path, length) = await http.DownloadAsync(endpoint, source, auth, "Foundry video download",
            (stream, token) => files.SaveMp4Async(fileName, "video", stream, token), cancellationToken,
            (error, _) => Task.FromResult(error.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone
                ? "The video may have expired. Generate it again."
                : null));
        return $"Saved video: {path} ({length:N0} bytes)";
    }

    private async Task<string> ReadImageAsync(string path, CancellationToken cancellationToken)
    {
        var (stream, _, mediaType) = files.OpenImage(path);
        await using (stream)
        {
            try
            {
                if (stream.Length > ImageLimitBytes)
                {
                    throw new McpException("The input image must be 10 MB or smaller.");
                }

                var bytes = new byte[stream.Length];
                await stream.ReadExactlyAsync(bytes, cancellationToken);
                return $"data:{mediaType};base64,{Convert.ToBase64String(bytes)}";
            }
            catch (IOException)
            {
                throw new McpException("The image file could not be read.");
            }
        }
    }

    private async Task<VideoJob> GetJobAsync(
        Uri endpoint, RequestAuth auth, VideoFamily family, string requestId, CancellationToken cancellationToken)
    {
        using var response = await http.SendAsync(
            () => new HttpRequestMessage(HttpMethod.Get, family.CreateUri(endpoint, $"requests/{requestId}/status")),
            auth, Service, cancellationToken, DescribeJobErrorAsync);
        return await ReadJsonAsync(response, VideoJson.Default.VideoJob, cancellationToken)
            ?? throw new McpException("The video service returned an empty status.");
    }

    // A failed job is also reported as COMPLETED; only the error fields tell it apart.
    private static string ReadStatus(VideoJob job) => job.Status switch
    {
        _ when job.ErrorType is not null || job.Error is { ValueKind: not JsonValueKind.Null } => VideoStatus.Failed,
        "IN_QUEUE" => VideoStatus.InQueue,
        "IN_PROGRESS" => VideoStatus.InProgress,
        "COMPLETED" => VideoStatus.Completed,
        "FAILED" or "ERROR" or "CANCELLED" => VideoStatus.Failed,
        _ => throw new McpException("The video service returned an unrecognized job status.")
    };

    private static async Task<T?> ReadJsonAsync<T>(
        HttpResponseMessage response, JsonTypeInfo<T> typeInfo, CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync(typeInfo, cancellationToken);
        }
        catch (JsonException)
        {
            throw new McpException("The video service returned invalid JSON.");
        }
    }

    private static async Task<string?> DescribeJobErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken) =>
        await DescribeErrorAsync(response, cancellationToken)
            ?? (response.StatusCode == HttpStatusCode.NotFound
                ? "Check the job ID, and that VIDEO_ENDPOINT or FOUNDRY_ENDPOINT is the resource that created it."
                : null);

    private static async Task<string?> DescribeErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        VideoError? error;
        try
        {
            error = await response.Content.ReadFromJsonAsync(VideoJson.Default.VideoError, cancellationToken);
        }
        catch (JsonException)
        {
            return null;
        }

        return DescribeCode(error?.ErrorType)
            ?? DescribeCode(ReadString(error?.Error, "code"))
            ?? (error?.Detail is { ValueKind: JsonValueKind.Array } detail
                ? detail.EnumerateArray().Select(item => DescribeCode(ReadString(item, "type"))).FirstOrDefault(text => text is not null)
                : null);
    }

    private static string? ReadString(JsonElement? element, string name) =>
        element is { ValueKind: JsonValueKind.Object } value
        && value.TryGetProperty(name, out var property)
        && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;

    private const string UnknownFailure = "The service did not give a recognized reason. Submit a new job to try again.";

    // Remote messages can quote the prompt or input, so only these fixed texts reach the client.
    private static string? DescribeCode(string? code) => code switch
    {
        "content_policy_violation" or "safety_check_error" =>
            "The prompt or image was blocked by a safety check. Change it and submit a new job.",
        "schema_validation_error" or "value_error" or "input_value_error" or "missing" or "one_of"
            or "feature_not_supported" =>
            "The service rejected the request parameters. Check the options supported by the model.",
        "wrong_deployment_name" => "Check the deployment name configured for this model.",
        "image_too_small" => "The input image is too small.",
        "image_too_large" or "file_too_large" => "The input image is too large.",
        "image_load_error" or "unsupported_image_format" => "The input image could not be read by the service.",
        "face_detection_error" => "The service could not detect a face in the input image.",
        "no_media_generated" => "The model did not produce a video. Change the prompt and submit a new job.",
        "generation_timeout" or "request_timeout" or "startup_timeout" =>
            "Generation timed out. Submit a new job to try again.",
        "internal_server_error" or "internal_error" or "downstream_service_error" or "downstream_service_unavailable"
            or "runner_scheduling_failure" or "runner_connection_timeout" or "runner_disconnected"
            or "runner_connection_refused" or "runner_connection_error" or "runner_incomplete_response"
            or "runner_server_error" =>
            "The video service had a temporary problem. Submit a new job to try again.",
        _ => null
    };

    private static class VideoStatus
    {
        public const string InQueue = "IN_QUEUE";
        public const string InProgress = "IN_PROGRESS";
        public const string Completed = "COMPLETED";
        public const string Failed = "FAILED";
    }
}
