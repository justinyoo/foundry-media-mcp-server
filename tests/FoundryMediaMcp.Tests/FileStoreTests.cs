using System.Diagnostics;
using ModelContextProtocol;

namespace FoundryMediaMcp.Tests;

public sealed class FileStoreTests
{
    [Fact]
    public void InputsMustResolveWithinConfiguredOrOutputDirectory()
    {
        using var temp = new TestDirectory();
        var output = temp.CreateDirectory("output");
        var input = temp.CreateDirectory("input");
        var neighbor = temp.CreateDirectory("input-neighbor");
        var allowed = Path.Combine(input, "allowed.png");
        var generated = Path.Combine(output, "generated.png");
        var outside = Path.Combine(neighbor, "outside.png");
        File.WriteAllBytes(allowed, [1]);
        File.WriteAllBytes(generated, [2]);
        File.WriteAllBytes(outside, [3]);
        var store = new FileStore(new FoundrySettings { OutputDir = output, InputRoot = input });

        Assert.Equal(Path.GetFullPath(allowed), store.ResolveInput(allowed));
        Assert.Equal(Path.GetFullPath(generated), store.ResolveInput(generated));
        Assert.Throws<McpException>(() => store.ResolveInput(outside));
        Assert.Throws<McpException>(() => store.ResolveInput(Path.Combine(input, "..", "input-neighbor", "outside.png")));
        Assert.Throws<McpException>(() => store.ResolveInput("relative.png"));
    }

    [Fact]
    public void WithoutInputRootOnlyOutputDirectoryIsAllowed()
    {
        using var temp = new TestDirectory();
        var output = temp.CreateDirectory("output");
        var outside = temp.CreateDirectory("outside");
        var outputFile = Path.Combine(output, "generated.png");
        var outsideFile = Path.Combine(outside, "other.png");
        File.WriteAllBytes(outputFile, [1]);
        File.WriteAllBytes(outsideFile, [2]);
        var store = new FileStore(new FoundrySettings { OutputDir = output });

        Assert.Equal(Path.GetFullPath(outputFile), store.ResolveInput(outputFile));
        Assert.Throws<McpException>(() => store.ResolveInput(outsideFile));
    }

    [Fact]
    public void OutsidePathsAreRejectedBeforeCheckingWhetherTheyExist()
    {
        using var temp = new TestDirectory();
        var output = temp.CreateDirectory("output");
        var input = temp.CreateDirectory("input");
        var store = new FileStore(new FoundrySettings { OutputDir = output, InputRoot = input });
        var missingOutside = Path.Combine(temp.Path, "outside", "missing.png");

        var error = Assert.Throws<McpException>(() => store.ResolveInput(missingOutside));
        Assert.Contains("inside INPUT_ROOT or OUTPUT_DIR", error.Message);

        if (OperatingSystem.IsWindows())
        {
            var networkPath = @"\\192.0.2.123\share\missing.png";
            var networkError = Assert.Throws<McpException>(() => store.ResolveInput(networkPath));
            Assert.Contains("inside INPUT_ROOT or OUTPUT_DIR", networkError.Message);
        }
    }

    [Fact]
    public void SymbolicLinkCannotEscapeAnAllowedDirectory()
    {
        using var temp = new TestDirectory();
        var output = temp.CreateDirectory("output");
        var input = temp.CreateDirectory("input");
        var outside = temp.CreateDirectory("outside");
        var outsideFile = Path.Combine(outside, "secret.png");
        File.WriteAllBytes(outsideFile, [1]);
        var link = Path.Combine(input, "linked");
        Directory.CreateSymbolicLink(link, outside);
        try
        {
            var store = new FileStore(new FoundrySettings { OutputDir = output, InputRoot = input });
            Assert.Throws<McpException>(() => store.ResolveInput(Path.Combine(link, "secret.png")));
        }
        finally
        {
            Directory.Delete(link);
        }
    }

    [Fact]
    public void ConfiguredRootMayItselfBeASymbolicLink()
    {
        using var temp = new TestDirectory();
        var output = temp.CreateDirectory("output");
        var input = temp.CreateDirectory("input");
        var file = Path.Combine(input, "allowed.png");
        File.WriteAllBytes(file, [1]);
        var link = Path.Combine(temp.Path, "input-link");
        Directory.CreateSymbolicLink(link, input);
        try
        {
            var store = new FileStore(new FoundrySettings { OutputDir = output, InputRoot = link });
            Assert.Equal(Path.GetFullPath(file), store.ResolveInput(Path.Combine(link, "allowed.png")));
        }
        finally
        {
            Directory.Delete(link);
        }
    }

    [Fact]
    public async Task WindowsJunctionCannotEscapeAnAllowedDirectory()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var temp = new TestDirectory();
        var output = temp.CreateDirectory("output");
        var input = temp.CreateDirectory("input");
        var outside = temp.CreateDirectory("outside");
        File.WriteAllBytes(Path.Combine(outside, "secret.png"), [1]);
        var link = Path.Combine(input, "junction");
        var start = new ProcessStartInfo
        {
            FileName = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        start.ArgumentList.Add("/c");
        start.ArgumentList.Add("mklink");
        start.ArgumentList.Add("/J");
        start.ArgumentList.Add(link);
        start.ArgumentList.Add(outside);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not create a junction.");
        var stdout = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var stderr = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.True(process.ExitCode == 0, (await stdout) + (await stderr));
        try
        {
            var store = new FileStore(new FoundrySettings { OutputDir = output, InputRoot = input });
            Assert.Throws<McpException>(() => store.ResolveInput(Path.Combine(link, "secret.png")));
        }
        finally
        {
            Directory.Delete(link);
        }
    }

    [Fact]
    public async Task ConcurrentOutputNamesNeverOverwriteExistingFiles()
    {
        using var temp = new TestDirectory();
        var output = temp.CreateDirectory("output");
        var existing = Path.Combine(output, "same.png");
        await File.WriteAllTextAsync(existing, "original", TestContext.Current.CancellationToken);
        var store = new FileStore(new FoundrySettings { OutputDir = output });

        var paths = await Task.WhenAll(Enumerable.Range(0, 12).Select(
            i => store.SaveAsync("same", "image", ".png", new byte[] { (byte)i }, CancellationToken.None)));

        Assert.Equal(12, paths.Distinct().Count());
        Assert.DoesNotContain(existing, paths);
        Assert.Equal("original", await File.ReadAllTextAsync(existing, TestContext.Current.CancellationToken));
        Assert.All(paths, path => Assert.True(File.Exists(path)));
    }

    [Fact]
    public async Task FilenameCannotChooseAnotherOutputDirectory()
    {
        using var temp = new TestDirectory();
        var output = temp.CreateDirectory("output");
        var store = new FileStore(new FoundrySettings { OutputDir = output });

        var result = await store.SaveAsync(@"..\..\escape.png", "image", ".png", new byte[] { 1 }, CancellationToken.None);

        Assert.Equal(Path.Combine(output, "escape.png"), result);
        Assert.False(File.Exists(Path.Combine(temp.Path, "escape.png")));
    }

    [Fact]
    public void FastTranscriptionRejectsFilesAtOrAboveItsSizeLimit()
    {
        FileStore.ValidateAudioLength(499_999_999);
        Assert.Throws<McpException>(() => FileStore.ValidateAudioLength(500_000_000));
    }

    [Fact]
    public async Task CancelledOutputDoesNotLeaveAnIncompleteFile()
    {
        using var temp = new TestDirectory();
        var output = temp.CreateDirectory("output");
        var store = new FileStore(new FoundrySettings { OutputDir = output });
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            store.SaveAsync("cancelled", "image", ".png", new byte[8192], cancellation.Token));

        Assert.Empty(Directory.GetFiles(output));
    }

    [Fact]
    public void ImageExtensionMustMatchFileContents()
    {
        using var temp = new TestDirectory();
        var output = temp.CreateDirectory("output");
        var fakeImage = Path.Combine(output, "fake.png");
        File.WriteAllText(fakeImage, "not a PNG");
        var store = new FileStore(new FoundrySettings { OutputDir = output });

        Assert.Throws<McpException>(() => store.OpenImage(fakeImage));
    }
}
