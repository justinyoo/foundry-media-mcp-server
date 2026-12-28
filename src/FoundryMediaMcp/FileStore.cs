using ModelContextProtocol;

namespace FoundryMediaMcp;

internal sealed class FileStore(FoundrySettings settings)
{
    private const long AudioLimitBytes = 500_000_000;
    private const int Mp4HeaderBytes = 12;

    public string ResolveInput(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
        {
            throw new McpException("Input files must use absolute paths.");
        }

        try
        {
            var fullPath = Path.GetFullPath(path);
            var configuredOutput = settings.RequireOutputDirectory();
            var outputRoot = Directory.Exists(configuredOutput) ? ResolveExistingPath(configuredOutput) : null;
            var outputCandidate = outputRoot is not null
                && (IsInside(configuredOutput, fullPath) || IsInside(outputRoot, fullPath));

            string? inputRoot = null;
            if (!outputCandidate)
            {
                var configuredInput = settings.GetInputDirectory();
                if (configuredInput is not null)
                {
                    if (!Directory.Exists(configuredInput))
                    {
                        throw new McpException("FOUNDRY_MEDIA_INPUT_DIR does not exist or cannot be accessed.");
                    }

                    inputRoot = ResolveExistingPath(configuredInput);
                    if (!IsInside(configuredInput, fullPath) && !IsInside(inputRoot, fullPath))
                    {
                        throw new McpException("Input files must be inside FOUNDRY_MEDIA_INPUT_DIR or FOUNDRY_MEDIA_OUTPUT_DIR.");
                    }
                }
                else
                {
                    throw new McpException("Input files must be inside FOUNDRY_MEDIA_INPUT_DIR or FOUNDRY_MEDIA_OUTPUT_DIR.");
                }
            }

            var resolved = ResolveExistingPath(fullPath);
            if ((File.GetAttributes(resolved) & FileAttributes.Directory) != 0)
            {
                throw new McpException("The input path must name a file.");
            }

            if (outputRoot is not null && IsInside(outputRoot, resolved))
            {
                return resolved;
            }

            if (inputRoot is null && settings.GetInputDirectory() is { } configuredInputRoot)
            {
                if (!Directory.Exists(configuredInputRoot))
                {
                    throw new McpException("FOUNDRY_MEDIA_INPUT_DIR does not exist or cannot be accessed.");
                }

                inputRoot = ResolveExistingPath(configuredInputRoot);
            }

            if (inputRoot is not null)
            {
                if (IsInside(inputRoot, resolved))
                {
                    return resolved;
                }
            }

            throw new McpException("Input files must be inside FOUNDRY_MEDIA_INPUT_DIR or FOUNDRY_MEDIA_OUTPUT_DIR.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new McpException("The input file or its allowed directory cannot be accessed safely.");
        }
    }

    public (FileStream Stream, string Name, string MediaType) OpenImage(string path)
    {
        var resolved = ResolveInput(path);
        var mediaType = Path.GetExtension(resolved).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            _ => throw new McpException("Image inputs must be PNG or JPEG files.")
        };
        var stream = OpenRead(resolved);
        var accepted = false;
        try
        {
            Span<byte> header = stackalloc byte[8];
            var required = mediaType == "image/png" ? 8 : 3;
            var read = stream.ReadAtLeast(header, required, throwOnEndOfStream: false);
            var valid = mediaType == "image/png"
                ? read >= 8 && header.SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })
                : read >= 3 && header[0] == 0xff && header[1] == 0xd8 && header[2] == 0xff;
            if (!valid)
            {
                throw new McpException("The image content does not match its PNG or JPEG extension.");
            }

            stream.Position = 0;
            accepted = true;
            return (stream, Path.GetFileName(resolved), mediaType);
        }
        catch (IOException)
        {
            throw new McpException("The image file could not be read.");
        }
        finally
        {
            if (!accepted)
            {
                stream.Dispose();
            }
        }
    }

    public (FileStream Stream, string Name, string MediaType) OpenAudio(string path)
    {
        var resolved = ResolveInput(path);
        var mediaType = Path.GetExtension(resolved).ToLowerInvariant() switch
        {
            ".wav" => "audio/wav",
            ".mp3" => "audio/mpeg",
            ".ogg" or ".opus" or ".spx" => "audio/ogg",
            ".flac" => "audio/flac",
            ".wma" => "audio/x-ms-wma",
            ".aac" => "audio/aac",
            ".amr" => "audio/amr",
            ".webm" => "audio/webm",
            _ => throw new McpException("Audio input has an unsupported file extension.")
        };
        var stream = OpenRead(resolved);
        var accepted = false;
        try
        {
            ValidateAudioLength(stream.Length);
            accepted = true;
            return (stream, Path.GetFileName(resolved), mediaType);
        }
        catch (IOException)
        {
            throw new McpException("The audio file could not be read.");
        }
        finally
        {
            if (!accepted)
            {
                stream.Dispose();
            }
        }
    }

    public static void ValidateAudioLength(long length)
    {
        if (length <= 0)
        {
            throw new McpException("The audio file is empty.");
        }

        if (length >= AudioLimitBytes)
        {
            throw new McpException("Fast transcription requires an audio file smaller than 500 MB.");
        }
    }

    /// <summary>Confirms that a result can be saved. Call this before any request that is billed.</summary>
    public void ValidateOutput(string? fileName, string prefix)
    {
        _ = OutputStem(fileName, prefix);
        var probe = Path.Combine(PrepareOutputDirectory(), $".write-test-{Guid.NewGuid():N}.tmp");
        try
        {
            using var stream = new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1,
                FileOptions.DeleteOnClose);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new McpException("FOUNDRY_MEDIA_OUTPUT_DIR is not writable.");
        }
    }

    private string PrepareOutputDirectory()
    {
        var output = settings.RequireOutputDirectory();
        try
        {
            Directory.CreateDirectory(output);
            return ResolveExistingPath(output);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new McpException("FOUNDRY_MEDIA_OUTPUT_DIR cannot be created or accessed safely.");
        }
    }

    public Task<string> SaveAsync(
        string? fileName,
        string prefix,
        string extension,
        ReadOnlyMemory<byte> bytes,
        CancellationToken cancellationToken) =>
        SaveAsync(fileName, prefix, extension,
            async (stream, token) => await stream.WriteAsync(bytes, token), cancellationToken);

    /// <summary>Streams an MP4 into FOUNDRY_MEDIA_OUTPUT_DIR and removes it again if it is invalid or incomplete.</summary>
    public async Task<(string Path, long Length)> SaveMp4Async(
        string? fileName,
        string prefix,
        Stream source,
        CancellationToken cancellationToken)
    {
        long length = 0;
        var path = await SaveAsync(fileName, prefix, ".mp4", async (stream, token) =>
        {
            var buffer = new byte[81920];
            var read = await ReadAsync(buffer, minimum: Mp4HeaderBytes, token);
            if (read < Mp4HeaderBytes || !buffer.AsSpan(4, 4).SequenceEqual("ftyp"u8))
            {
                throw new McpException("The video service did not return an MP4 file.");
            }

            while (read > 0)
            {
                await stream.WriteAsync(buffer.AsMemory(0, read), token);
                length += read;
                read = await ReadAsync(buffer, minimum: 1, token);
            }
        }, cancellationToken);
        return (path, length);

        async Task<int> ReadAsync(byte[] buffer, int minimum, CancellationToken token)
        {
            try
            {
                return await source.ReadAtLeastAsync(buffer, minimum, throwOnEndOfStream: false, token);
            }
            catch (IOException)
            {
                throw new McpException("The video download was interrupted. Try download_video again.");
            }
        }
    }

    private async Task<string> SaveAsync(
        string? fileName,
        string prefix,
        string extension,
        Func<Stream, CancellationToken, Task> writeAsync,
        CancellationToken cancellationToken)
    {
        var output = PrepareOutputDirectory();
        var stem = OutputStem(fileName, prefix);
        for (var suffix = 0; ; suffix++)
        {
            var name = suffix == 0 ? stem + extension : $"{stem}-{suffix}{extension}";
            var path = Path.Combine(output, name);
            FileStream stream;
            try
            {
                stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096,
                    FileOptions.Asynchronous | FileOptions.SequentialScan);
            }
            catch (IOException) when (File.Exists(path) || Directory.Exists(path))
            {
                continue;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new McpException("The output file could not be created.");
            }

            var completed = false;
            try
            {
                await using (stream)
                {
                    await writeAsync(stream, cancellationToken);
                    await stream.FlushAsync(cancellationToken);
                }

                completed = true;
                return path;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new McpException("The output file could not be written.");
            }
            finally
            {
                if (!completed)
                {
                    RemoveIncomplete(path);
                }
            }
        }
    }

    private static FileStream OpenRead(string path)
    {
        try
        {
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new McpException("The input file could not be opened.");
        }
    }

    private static string ResolveExistingPath(string path, int depth = 0)
    {
        if (depth > 40)
        {
            throw new IOException("Too many symbolic links.");
        }

        var full = Path.GetFullPath(path);
        var root = Path.GetPathRoot(full) ?? throw new IOException("Path has no root.");
        var current = root;
        var segments = full[root.Length..].Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);
        foreach (var segment in segments)
        {
            var next = Path.Combine(current, segment);
            var attributes = File.GetAttributes(next);
            if ((attributes & FileAttributes.ReparsePoint) == 0)
            {
                current = next;
                continue;
            }

            FileSystemInfo entry = (attributes & FileAttributes.Directory) != 0
                ? new DirectoryInfo(next)
                : new FileInfo(next);
            var target = entry.ResolveLinkTarget(returnFinalTarget: true)
                ?? throw new IOException("The path contains an unsupported reparse point.");
            current = ResolveExistingPath(target.FullName, depth + 1);
        }

        return Path.GetFullPath(current);
    }

    private static bool IsInside(string root, string path)
    {
        var relative = Path.GetRelativePath(root, path);
        return relative != "."
            && relative != ".."
            && !Path.IsPathRooted(relative)
            && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            && !relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal);
    }

    private static string OutputStem(string? fileName, string prefix)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return $"{prefix}-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}";
        }

        var separator = Math.Max(fileName.LastIndexOf('/'), fileName.LastIndexOf('\\'));
        var leaf = fileName[(separator + 1)..];
        var stem = Path.GetFileNameWithoutExtension(leaf);
        var reserved = stem.Split('.')[0].ToUpperInvariant();
        var isReserved = reserved is "CON" or "PRN" or "AUX" or "NUL"
            || (reserved.Length == 4 && (reserved.StartsWith("COM", StringComparison.Ordinal)
                || reserved.StartsWith("LPT", StringComparison.Ordinal)) && reserved[3] is >= '1' and <= '9');
        if (string.IsNullOrWhiteSpace(stem) || stem is "." or ".." || stem.Length > 180
            || stem.EndsWith(' ') || stem.EndsWith('.') || isReserved
            || stem.Any(c => char.IsControl(c) || "<>:\"|?*".Contains(c)))
        {
            throw new McpException("The output file name is invalid.");
        }

        return stem;
    }

    private static void RemoveIncomplete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new McpException("An incomplete output file could not be removed.");
        }
    }
}
