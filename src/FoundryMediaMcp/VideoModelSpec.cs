using ModelContextProtocol;

namespace FoundryMediaMcp;

/// <summary>Routes, deployment names, and local limits of a fal video model on Microsoft Foundry.</summary>
internal sealed record VideoModelSpec(
    VideoModel Model,
    string DisplayName,
    string DefaultDeployment,
    string DeploymentVariable,
    VideoFamily Family,
    string TextRoute,
    string ImageRoute,
    int[] Durations,
    int DefaultDuration,
    string[] Resolutions,
    string[] TextAspectRatios,
    string[] ImageAspectRatios,
    int MaxPromptLength,
    bool SupportsSilentVideo = true)
{
    private static readonly int[] KlingDurations = [.. Enumerable.Range(3, 13)];
    private static readonly int[] MiniMaxDurations = [.. Enumerable.Range(1, 15)];
    private static readonly string[] MiniMaxResolutions = ["480P", "768P", "1080P"];
    private static readonly string[] MiniMaxAspectRatios = ["21:9", "16:9", "4:3", "1:1", "3:4", "9:16"];

    public static IReadOnlyList<VideoModelSpec> All { get; } =
    [
        new(VideoModel.KlingV3Pro, "Kling v3 Pro", "Fal-Kling-V3-Pro", "FAL_KLING_V3_PRO_DEPLOYMENT",
            VideoFamily.KlingV3Pro, "text-to-video", "image-to-video",
            KlingDurations, 5, [], ["16:9", "9:16", "1:1"], [], 2500),
        new(VideoModel.Ltx25Fast, "LTX 2.5 Fast", "Fal-LTX-2.5-Fast", "FAL_LTX_2_5_FAST_DEPLOYMENT",
            VideoFamily.Ltx25, "text-to-video/fast", "image-to-video/fast",
            [6, 8, 10, 12, 14, 16, 18, 20], 6, ["720p", "1080p", "1440p", "2160p"],
            ["16:9", "9:16"], ["auto", "16:9", "9:16"], 5000),
        new(VideoModel.Ltx25Pro, "LTX 2.5 Pro", "Fal-LTX-2.5-Pro", "FAL_LTX_2_5_PRO_DEPLOYMENT",
            VideoFamily.Ltx25, "text-to-video/pro", "image-to-video/pro",
            [6, 8, 10], 6, ["720p", "1080p"], ["16:9", "9:16"], ["auto", "16:9", "9:16"], 5000),
        new(VideoModel.MiniMaxH3Max, "MiniMax H3 Max", "Fal-MiniMax-H3-Max", "FAL_MINIMAX_H3_MAX_DEPLOYMENT",
            VideoFamily.MiniMaxH3Max, "text-to-video", "image-to-video",
            MiniMaxDurations, 5, MiniMaxResolutions, MiniMaxAspectRatios, [], 50000, SupportsSilentVideo: false),
        new(VideoModel.MiniMaxH3MaxTurbo, "MiniMax H3 Max Turbo", "Fal-MiniMax-H3-Max-Turbo", "FAL_MINIMAX_H3_MAX_TURBO_DEPLOYMENT",
            VideoFamily.MiniMaxH3MaxTurbo, "text-to-video", "image-to-video",
            MiniMaxDurations, 5, MiniMaxResolutions, MiniMaxAspectRatios, [], 50000, SupportsSilentVideo: false)
    ];

    public static VideoModelSpec Get(VideoModel model) =>
        All.FirstOrDefault(spec => spec.Model == model)
            ?? throw new McpException("Choose a supported video model.");

    public VideoGenerationRequest CreateRequest(
        string deployment,
        string prompt,
        string? imageDataUri,
        int? durationSeconds,
        string? resolution,
        string? aspectRatio,
        bool? generateAudio)
    {
        if (string.IsNullOrWhiteSpace(prompt))
        {
            throw new McpException("Provide a non-empty video prompt.");
        }

        if (prompt.Length > MaxPromptLength)
        {
            throw new McpException($"{DisplayName} accepts prompts of up to {MaxPromptLength} characters.");
        }

        var duration = durationSeconds ?? DefaultDuration;
        if (!Durations.Contains(duration))
        {
            throw new McpException($"{DisplayName} supports durationSeconds of {string.Join(", ", Durations)}.");
        }

        var hasImage = imageDataUri is not null;
        var selectedResolution = Choose(resolution, Resolutions, "resolution",
            "always uses its own resolution. Omit resolution");
        if (selectedResolution is "1440p" or "2160p" && duration > 10)
        {
            throw new McpException($"{DisplayName} supports up to 10 seconds at {selectedResolution}.");
        }

        var selectedAspectRatio = Choose(aspectRatio, hasImage ? ImageAspectRatios : TextAspectRatios, "aspectRatio",
            "follows the shape of the input image. Omit aspectRatio");
        if (generateAudio == false && !SupportsSilentVideo)
        {
            throw new McpException($"{DisplayName} always adds sound. Omit generateAudio, or choose a Kling or LTX model.");
        }

        var isKling = Family == VideoFamily.KlingV3Pro;
        return new VideoGenerationRequest(deployment, prompt, isKling ? duration.ToString() : duration)
        {
            Resolution = selectedResolution,
            AspectRatio = selectedAspectRatio,
            GenerateAudio = SupportsSilentVideo ? generateAudio : null,
            ImageUrl = isKling ? null : imageDataUri,
            StartImageUrl = isKling ? imageDataUri : null,
            // Foundry rejects MiniMax requests without this field, although fal's own API makes it optional.
            PromptExpansionMode = SupportsSilentVideo ? null : "balanced"
        };
    }

    private string? Choose(string? value, string[] allowed, string name, string unsupported)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (allowed.Length == 0)
        {
            throw new McpException($"{DisplayName} {unsupported}.");
        }

        return allowed.FirstOrDefault(item => item.Equals(value, StringComparison.OrdinalIgnoreCase))
            ?? throw new McpException($"{DisplayName} supports {name} of {string.Join(", ", allowed)}.");
    }
}

/// <summary>The queue that owns a job. Models in one family share status and result routes.</summary>
internal sealed record VideoFamily(string Id, string Route)
{
    public static readonly VideoFamily KlingV3Pro = new("kling-v3-pro", "kling/v3/pro");
    public static readonly VideoFamily Ltx25 = new("ltx-2.5", "lightricks/ltx-2.5");
    public static readonly VideoFamily MiniMaxH3Max = new("minimax-h3-max", "minimax/h3-max");
    public static readonly VideoFamily MiniMaxH3MaxTurbo = new("minimax-h3-max-turbo", "minimax/h3-max-turbo");

    private static readonly VideoFamily[] All = [KlingV3Pro, Ltx25, MiniMaxH3Max, MiniMaxH3MaxTurbo];

    public Uri CreateUri(Uri endpoint, string path) => new(endpoint, $"providers/falai/v1/{Route}/{path}");

    public string CreateJobId(string requestId) => $"{Id}:{requestId}";

    public static bool IsRequestId(string? value) =>
        value is { Length: > 0 and <= 128 } && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    public static (VideoFamily Family, string RequestId) ParseJobId(string? jobId)
    {
        var parts = jobId?.Trim().Split(':', 2);
        if (parts is [var id, var requestId]
            && All.FirstOrDefault(family => family.Id == id) is { } family
            && IsRequestId(requestId))
        {
            return (family, requestId);
        }

        throw new McpException("The job ID is invalid. Use the exact value returned by generate_video.");
    }
}
