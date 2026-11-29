using System.Buffers.Binary;
using System.ComponentModel;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace FoundryMediaMcp;

[McpServerToolType]
internal sealed class ImageTools(ApiHttp http, FoundrySettings settings, FileStore files)
{
    [McpServerTool(Name = "generate_image", Destructive = false, OpenWorld = true)]
    [Description("Generates a PNG image with the deployed MAI image model and saves it. Returns the saved file path.")]
    public async Task<IEnumerable<ContentBlock>> GenerateImage(
        [Description("Detailed description of the image to generate.")] string prompt,
        [Description("Width in pixels. Minimum 768.")] int width = 1024,
        [Description("Height in pixels. Minimum 768.")] int height = 1024,
        [Description("Transparent background. Supported by MAI-Image-2.7.")] bool transparentBackground = false,
        [Description("Optional file name without folder or extension.")] string? fileName = null,
        [Description("Also return the image inline. This consumes more context.")] bool includePreview = false,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(prompt))
        {
            throw new McpException("Provide a non-empty image prompt.");
        }

        if (width < 768 || height < 768)
        {
            throw new McpException("width and height must each be at least 768 pixels.");
        }

        files.ValidateOutput(fileName, "image");
        var (endpoint, key) = settings.RequireImage();
        var body = new ImageGenerationRequest(
            settings.ImageDeployment, prompt, width, height, transparentBackground ? "transparent" : null);
        using var response = await http.SendAsync(() => new HttpRequestMessage(
            HttpMethod.Post, new Uri(endpoint, "mai/v1/images/generations"))
        {
            Headers = { { "api-key", key } },
            Content = JsonContent.Create(body, ImageJson.Default.ImageGenerationRequest)
        }, "MAI image", cancellationToken);
        return await SaveImageAsync(response, fileName, includePreview, cancellationToken);
    }

    [McpServerTool(Name = "edit_image", Destructive = false, OpenWorld = true)]
    [Description("Edits or combines 1-5 local PNG/JPEG images within INPUT_ROOT or OUTPUT_DIR and saves the PNG result.")]
    public async Task<IEnumerable<ContentBlock>> EditImage(
        [Description("Edit instructions.")] string prompt,
        [Description("Absolute paths of 1-5 PNG or JPEG reference images.")] string[] imagePaths,
        [Description("Optional file name without folder or extension.")] string? fileName = null,
        [Description("Also return the image inline. This consumes more context.")] bool includePreview = false,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(prompt))
        {
            throw new McpException("Provide non-empty image edit instructions.");
        }

        if (imagePaths is not { Length: >= 1 and <= 5 })
        {
            throw new McpException("Provide 1 to 5 image paths.");
        }

        files.ValidateOutput(fileName, "image");
        var (endpoint, key) = settings.RequireImage();
        using var response = await http.SendAsync(
            () => CreateEditRequest(endpoint, key, prompt, imagePaths), "MAI image", cancellationToken);
        return await SaveImageAsync(response, fileName, includePreview, cancellationToken);
    }

    private HttpRequestMessage CreateEditRequest(Uri endpoint, string key, string prompt, string[] paths)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(endpoint, "mai/v1/images/edits"))
        {
            Headers = { { "api-key", key } },
            Content = new MultipartFormDataContent()
        };
        var complete = false;
        try
        {
            var form = (MultipartFormDataContent)request.Content;
            form.Add(new StringContent(settings.ImageDeployment), "model");
            form.Add(new StringContent(prompt), "prompt");
            foreach (var path in paths)
            {
                var (stream, name, mediaType) = files.OpenImage(path);
                var part = new StreamContent(stream);
                part.Headers.ContentType = new MediaTypeHeaderValue(mediaType);
                form.Add(part, "image", name);
            }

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

    private async Task<IEnumerable<ContentBlock>> SaveImageAsync(
        HttpResponseMessage response, string? fileName, bool includePreview, CancellationToken cancellationToken)
    {
        ImageResponse? result;
        try
        {
            result = await response.Content.ReadFromJsonAsync(ImageJson.Default.ImageResponse, cancellationToken);
        }
        catch (JsonException)
        {
            throw new McpException("The image service returned invalid JSON.");
        }

        var base64 = result?.Data is [{ B64Json: { Length: > 0 } data }, ..]
            ? data
            : throw new McpException("The image response did not contain data[0].b64_json.");
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(base64);
        }
        catch (FormatException)
        {
            throw new McpException("The image response contained invalid base64 data.");
        }

        if (!IsPng(bytes))
        {
            throw new McpException("The image service did not return a PNG file.");
        }

        var path = await files.SaveAsync(fileName, "image", ".png", bytes, cancellationToken);
        List<ContentBlock> blocks = [new TextContentBlock { Text = $"Saved image: {path} ({bytes.Length:N0} bytes)" }];
        if (includePreview)
        {
            blocks.Add(ImageContentBlock.FromBytes(bytes, "image/png"));
        }

        return blocks;
    }

    private static bool IsPng(byte[] bytes)
    {
        return bytes.Length >= 45
            && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })
            && bytes.AsSpan(8, 8).SequenceEqual(new byte[] { 0, 0, 0, 13, 73, 72, 68, 82 })
            && BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(16, 4)) > 0
            && BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(20, 4)) > 0
            && bytes.AsSpan(bytes.Length - 12, 12).SequenceEqual(new byte[] { 0, 0, 0, 0, 73, 69, 78, 68, 174, 66, 96, 130 });
    }
}
