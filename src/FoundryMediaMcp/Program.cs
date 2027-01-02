using System.Reflection;
using FoundryMediaMcp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

if (args.Length > 0 && args[0] == "init")
{
    Environment.ExitCode = InitCommand.Run(args[1..], new TerminalInitConsole(), readAzd: AzdEnvironment.Read);
    return;
}

if (args is ["--version"])
{
    // The SDK appends the commit as build metadata, which is not part of the package version.
    Console.WriteLine(typeof(FoundrySettings).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0]);
    return;
}

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Logging.SetMinimumLevel(LogLevel.Warning);

builder.Services.AddSingleton(FoundrySettings.FromEnvironment());
builder.Services.AddSingleton<IEntraTokenProvider, AzureEntraTokenProvider>();
builder.Services.AddSingleton<ApiHttp>();
builder.Services.AddSingleton<FileStore>();
builder.Services.AddHttpClient(ApiHttp.ClientName, client =>
{
    client.Timeout = TimeSpan.FromMinutes(5);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("foundry-media-mcp/0.1");
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    AllowAutoRedirect = false,
    UseCookies = false
});

builder.Services
    .AddMcpServer(options => options.ServerInstructions = """
        Image, video, and speech tools backed by Microsoft Foundry and Azure Speech.
        Video generation takes minutes: call generate_video, poll get_video_status, then call download_video.
        Generated files are saved in FOUNDRY_MEDIA_OUTPUT_DIR; tools return absolute file paths.
        Input files must be inside FOUNDRY_MEDIA_INPUT_DIR or FOUNDRY_MEDIA_OUTPUT_DIR, which default to ~/foundry-media/input and ~/foundry-media/output.
        Request inline image previews only when needed.
        """)
    .WithStdioServerTransport()
    .WithTools<ImageTools>(serializerOptions: ToolJson.Mcp)
    .WithTools<VideoTools>(serializerOptions: ToolJson.Mcp)
    .WithTools<SpeechTools>(serializerOptions: ToolJson.Mcp)
    .WithProgressHeartbeat();

await builder.Build().RunAsync();
