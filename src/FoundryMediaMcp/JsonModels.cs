using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using ModelContextProtocol;

namespace FoundryMediaMcp;

[JsonConverter(typeof(JsonStringEnumConverter<AudioFormat>))]
internal enum AudioFormat { Mp3, Wav }

[JsonConverter(typeof(JsonStringEnumConverter<VideoModel>))]
internal enum VideoModel { KlingV3Pro, Ltx25Fast, Ltx25Pro, MiniMaxH3Max, MiniMaxH3MaxTurbo }

internal sealed record ImageGenerationRequest(string Model, string Prompt, int Width, int Height, string? Background);
internal sealed record ImageResponse(ImageData[]? Data);
internal sealed record ImageData(string? B64Json);
internal sealed record TranscriptionDefinition(string[] Locales);
internal sealed record TranscriptionResult(long DurationMilliseconds, TranscriptionPhrase[]? CombinedPhrases);
internal sealed record TranscriptionPhrase(string? Text);
internal sealed record VoiceInfo(string? ShortName, string? Locale, string? Gender, string? VoiceType, string[]? StyleList);

// Kling takes the duration as a string and the other models as a number.
internal sealed record VideoGenerationRequest(string Model, string Prompt, JsonNode Duration)
{
    public string? Resolution { get; init; }
    public string? AspectRatio { get; init; }
    public bool? GenerateAudio { get; init; }
    public string? ImageUrl { get; init; }
    public string? StartImageUrl { get; init; }
    public string? PromptExpansionMode { get; init; }
}

internal sealed record VideoJob(string? RequestId, string? Status, int? QueuePosition, string? ErrorType, JsonElement? Error);
internal sealed record VideoResult(VideoFile? Video);
internal sealed record VideoFile(string? Url);
internal sealed record VideoError(string? ErrorType, JsonElement? Detail, JsonElement? Error);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ImageGenerationRequest))]
[JsonSerializable(typeof(ImageResponse))]
internal partial class ImageJson : JsonSerializerContext;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(VideoGenerationRequest))]
[JsonSerializable(typeof(VideoJob))]
[JsonSerializable(typeof(VideoResult))]
[JsonSerializable(typeof(VideoError))]
internal partial class VideoJson : JsonSerializerContext;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(TranscriptionDefinition))]
[JsonSerializable(typeof(TranscriptionResult))]
[JsonSerializable(typeof(VoiceInfo[]))]
internal partial class SpeechJson : JsonSerializerContext;

[JsonSerializable(typeof(AudioFormat))]
[JsonSerializable(typeof(VideoModel))]
[JsonSerializable(typeof(int?))]
[JsonSerializable(typeof(bool?))]
[JsonSerializable(typeof(string[]))]
internal partial class ToolJsonContext : JsonSerializerContext;

internal static class ToolJson
{
    public static readonly JsonSerializerOptions Mcp = new(McpJsonUtilities.DefaultOptions)
    {
        TypeInfoResolver = JsonTypeInfoResolver.Combine(ToolJsonContext.Default, McpJsonUtilities.DefaultOptions.TypeInfoResolver)
    };
}
