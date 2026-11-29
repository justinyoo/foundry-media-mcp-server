using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using ModelContextProtocol;

namespace FoundryMediaMcp;

[JsonConverter(typeof(JsonStringEnumConverter<AudioFormat>))]
internal enum AudioFormat { Mp3, Wav }

internal sealed record ImageGenerationRequest(string Model, string Prompt, int Width, int Height, string? Background);
internal sealed record ImageResponse(ImageData[]? Data);
internal sealed record ImageData(string? B64Json);
internal sealed record TranscriptionDefinition(string[] Locales);
internal sealed record TranscriptionResult(long DurationMilliseconds, TranscriptionPhrase[]? CombinedPhrases);
internal sealed record TranscriptionPhrase(string? Text);
internal sealed record VoiceInfo(string? ShortName, string? Locale, string? Gender, string? VoiceType, string[]? StyleList);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ImageGenerationRequest))]
[JsonSerializable(typeof(ImageResponse))]
internal partial class ImageJson : JsonSerializerContext;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(TranscriptionDefinition))]
[JsonSerializable(typeof(TranscriptionResult))]
[JsonSerializable(typeof(VoiceInfo[]))]
internal partial class SpeechJson : JsonSerializerContext;

[JsonSerializable(typeof(AudioFormat))]
[JsonSerializable(typeof(string[]))]
internal partial class ToolJsonContext : JsonSerializerContext;

internal static class ToolJson
{
    public static readonly JsonSerializerOptions Mcp = new(McpJsonUtilities.DefaultOptions)
    {
        TypeInfoResolver = JsonTypeInfoResolver.Combine(ToolJsonContext.Default, McpJsonUtilities.DefaultOptions.TypeInfoResolver)
    };
}
