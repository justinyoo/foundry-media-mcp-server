using System.ComponentModel;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security;
using System.Text;
using System.Text.Json;
using System.Xml;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace FoundryMediaMcp;

[McpServerToolType]
internal sealed class SpeechTools(ApiHttp http, FoundrySettings settings, FileStore files)
{
    [McpServerTool(Name = "text_to_speech", Destructive = false, OpenWorld = true)]
    [Description("Synthesizes speech with Azure Speech and saves the audio file. Output is capped at 10 minutes.")]
    public async Task<string> TextToSpeech(
        [Description("Plain text to speak, not SSML.")] string text,
        [Description("Voice such as ko-KR-SunHiNeural. Use list_voices to discover names.")] string voice = "ko-KR-SunHiNeural",
        [Description("Optional speaking style such as cheerful or sad.")] string? style = null,
        [Description("Optional speaking rate such as -10% or +20%.")] string? rate = null,
        [Description("Audio file format.")] AudioFormat format = AudioFormat.Mp3,
        [Description("Optional file name without folder or extension.")] string? fileName = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new McpException("Provide non-empty text to synthesize.");
        }

        if (string.IsNullOrWhiteSpace(voice))
        {
            throw new McpException("Provide a voice name with a locale, such as ko-KR-SunHiNeural.");
        }

        var parts = voice.Split('-');
        if (parts.Length < 3 || string.IsNullOrWhiteSpace(parts[0]) || string.IsNullOrWhiteSpace(parts[1]))
        {
            throw new McpException("Provide a voice name with a locale, such as ko-KR-SunHiNeural.");
        }

        ValidateXml(text, "text");
        ValidateXml(voice, "voice");
        if (style is not null) ValidateXml(style, "style");
        if (rate is not null) ValidateXml(rate, "rate");

        var language = SecurityElement.Escape($"{parts[0]}-{parts[1]}");
        var content = SecurityElement.Escape(text);
        if (rate is not null)
        {
            content = $"<prosody rate=\"{SecurityElement.Escape(rate)}\">{content}</prosody>";
        }

        if (style is not null)
        {
            content = $"<mstts:express-as style=\"{SecurityElement.Escape(style)}\">{content}</mstts:express-as>";
        }

        var ssml = $"""<speak version="1.0" xmlns="http://www.w3.org/2001/10/synthesis" xmlns:mstts="https://www.w3.org/2001/mstts" xml:lang="{language}"><voice name="{SecurityElement.Escape(voice)}">{content}</voice></speak>""";
        var (outputFormat, extension) = format switch
        {
            AudioFormat.Mp3 => ("audio-24khz-160kbitrate-mono-mp3", ".mp3"),
            AudioFormat.Wav => ("riff-24khz-16bit-mono-pcm", ".wav"),
            _ => throw new McpException("Audio format must be Mp3 or Wav.")
        };

        files.ValidateOutput(fileName, "speech");
        var (endpoint, key) = settings.RequireTts();
        using var response = await http.SendAsync(() => new HttpRequestMessage(
            HttpMethod.Post, new Uri(endpoint, "cognitiveservices/v1"))
        {
            Headers = { { "Ocp-Apim-Subscription-Key", key }, { "X-Microsoft-OutputFormat", outputFormat } },
            Content = new StringContent(ssml, Encoding.UTF8, "application/ssml+xml")
        }, "Azure Speech TTS", cancellationToken);
        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        if (bytes.Length == 0)
        {
            throw new McpException("The speech service returned an empty audio file.");
        }

        var path = await files.SaveAsync(fileName, "speech", extension, bytes, cancellationToken);
        return $"Saved audio: {path} ({bytes.Length:N0} bytes, {outputFormat})";
    }

    [McpServerTool(Name = "list_voices", ReadOnly = true, OpenWorld = true)]
    [Description("Lists Azure Speech text-to-speech voices for a locale.")]
    public async Task<string> ListVoices(
        [Description("Locale such as ko-KR.")] string locale = "ko-KR",
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(locale))
        {
            throw new McpException("Provide a locale, such as ko-KR.");
        }

        var (endpoint, key) = settings.RequireTts();
        using var response = await http.SendAsync(() => new HttpRequestMessage(
            HttpMethod.Get, new Uri(endpoint, "cognitiveservices/voices/list"))
        {
            Headers = { { "Ocp-Apim-Subscription-Key", key } }
        }, "Azure Speech voices", cancellationToken);

        VoiceInfo[]? voices;
        try
        {
            voices = await response.Content.ReadFromJsonAsync(SpeechJson.Default.VoiceInfoArray, cancellationToken);
        }
        catch (JsonException)
        {
            throw new McpException("The voice service returned invalid JSON.");
        }

        if (voices is null || voices.Any(v => v is null || string.IsNullOrWhiteSpace(v.ShortName) || string.IsNullOrWhiteSpace(v.Locale)))
        {
            throw new McpException("The voice service returned an invalid voice list.");
        }

        var lines = voices
            .Where(v => string.Equals(v.Locale, locale, StringComparison.OrdinalIgnoreCase))
            .Select(v => $"{v.ShortName} ({v.Gender ?? "unknown"}, {v.VoiceType ?? "unknown"}{(v.StyleList is { Length: > 0 } styles ? ", styles: " + string.Join('/', styles) : "")})");
        var result = string.Join('\n', lines);
        return result.Length > 0 ? result : $"No voices found for {locale}.";
    }

    [McpServerTool(Name = "speech_to_text", ReadOnly = true, OpenWorld = true)]
    [Description("Transcribes a local audio file in INPUT_ROOT or OUTPUT_DIR. Audio must be under 500 MB and 5 hours.")]
    public async Task<string> SpeechToText(
        [Description("Absolute path of the audio file.")] string audioPath,
        [Description("Expected locale such as ko-KR.")] string locale = "ko-KR",
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(locale))
        {
            throw new McpException("Provide a locale, such as ko-KR.");
        }

        var (endpoint, key) = settings.RequireStt();
        var definition = JsonSerializer.Serialize(new TranscriptionDefinition([locale]), SpeechJson.Default.TranscriptionDefinition);
        using var response = await http.SendAsync(
            () => CreateTranscriptionRequest(endpoint, key, audioPath, definition),
            "Azure Speech STT", cancellationToken);

        TranscriptionResult? result;
        try
        {
            result = await response.Content.ReadFromJsonAsync(SpeechJson.Default.TranscriptionResult, cancellationToken);
        }
        catch (JsonException)
        {
            throw new McpException("The transcription service returned invalid JSON.");
        }

        if (result?.CombinedPhrases is null || result.CombinedPhrases.Any(phrase => phrase?.Text is null))
        {
            throw new McpException("The transcription service returned an invalid response.");
        }

        return result.CombinedPhrases is [{ Text: { Length: > 0 } transcript }, ..]
            ? transcript
            : "(no speech recognized)";
    }

    private HttpRequestMessage CreateTranscriptionRequest(Uri endpoint, string key, string path, string definition)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(
            endpoint, "speechtotext/transcriptions:transcribe?api-version=2025-10-15"))
        {
            Headers = { { "Ocp-Apim-Subscription-Key", key } },
            Content = new MultipartFormDataContent()
        };
        var complete = false;
        try
        {
            var form = (MultipartFormDataContent)request.Content;
            var (stream, name, mediaType) = files.OpenAudio(path);
            var audio = new StreamContent(stream);
            audio.Headers.ContentType = new MediaTypeHeaderValue(mediaType);
            form.Add(audio, "audio", name);
            form.Add(new StringContent(definition), "definition");
            complete = true;
            return request;
        }
        finally
        {
            if (!complete)
            {
                request.Dispose();
            }
        }
    }

    private static void ValidateXml(string value, string name)
    {
        try
        {
            XmlConvert.VerifyXmlChars(value);
        }
        catch (XmlException)
        {
            throw new McpException($"{name} contains characters that cannot be used in speech synthesis.");
        }
    }
}
