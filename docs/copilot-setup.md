# Copilot Setup

## Building and Publishing from Source

When running `init` from source, run the following command from the repository root:

```bash
dotnet run --project src/FoundryMediaMcp/FoundryMediaMcp.csproj -- init
```

If no release is available or you want to build it yourself, publish the executable from the repository root on the target OS:

```powershell
# Windows
dotnet publish src/FoundryMediaMcp/FoundryMediaMcp.csproj `
    -c Release -r win-x64 --self-contained true -o artifacts/publish/win-x64
```

```bash
# Linux
dotnet publish src/FoundryMediaMcp/FoundryMediaMcp.csproj \
    -c Release -r linux-x64 --self-contained true -o artifacts/publish/linux-x64
```

```bash
# macOS
dotnet publish src/FoundryMediaMcp/FoundryMediaMcp.csproj \
    -c Release -r osx-arm64 --self-contained true -o artifacts/publish/osx-arm64
```

Replace the runtime identifier (`win-x64`, `linux-x64`, or `osx-arm64`) if your computer has a different architecture. The supported ones are `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `osx-x64`, and `osx-arm64`.

The published executable is located at `artifacts/publish/<RID>/foundry-media` (with a `.exe` extension on Windows).

Self-published executables can also be configured using the `init` argument. Do not pass `init` when registering the server with an MCP client.

See the [Contributing Guide](../CONTRIBUTING.md#native-aot-publishing) for Native AOT publishing prerequisites and testing instructions.

## Registering with GitHub Copilot CLI

The [plugin](plugin.md) registers the server for you. To register it yourself, for example because you want to choose the method, version, or timeout, follow this section.

You can edit GitHub Copilot CLI's user configuration at `~/.copilot/mcp-config.json` directly or enter the server and environment variables using the `/mcp add` form. The configuration is saved so you do not need to re-enter it on every run.

Run `init` once before you register the server. See the [Quickstart](../README.md#3-initialize-settings) for the command of each installation method. The server reads settings from `~/.foundry-media/.env` regardless of the method.

### Registering the npm Package

This requires [Node.js 22+](https://nodejs.org/). `npx` downloads the server the first time and uses the latest version from then on.

```json
{
  "mcpServers": {
    "foundry-media": {
      "type": "local",
      "command": "npx",
      "args": ["-y", "foundry-media"],
      "tools": ["*"]
    }
  }
}
```

- To keep a specific version, use `foundry-media@<version>`.
- Previews are published with the `latest` tag until the first stable version. After that, use `foundry-media@next` to get previews.

### Registering the NuGet Package

This requires the [.NET SDK 10+](https://dotnet.microsoft.com/download). `dnx` downloads the server the first time. After that, it checks for a new version at each start, but uses the downloaded one if nuget.org does not respond right away.

```json
{
  "mcpServers": {
    "foundry-media": {
      "type": "local",
      "command": "dnx",
      "args": ["foundry-media", "--prerelease", "--yes", "--verbosity", "quiet"],
      "tools": ["*"]
    }
  }
}
```

- `--prerelease` is required while only preview versions are available. Without it, `dnx` reports that the package is not found.
- `--verbosity quiet` keeps `dnx` messages out of standard output, which is reserved for MCP messages.
- To keep a specific version, use `foundry-media@<version>` and remove `--prerelease`. The two cannot be combined.

### Registering an Installed Command

To avoid checking for a new version each time the server starts, install the command with `npm install --global foundry-media` or `dotnet tool install --global foundry-media --prerelease`. Then set `command` to `foundry-media` and `args` to `[]`. To see which version is installed, run `foundry-media --version`.

### Registering the AOT Binary

When registering the native binary, replace `/path/to/home` below with the full path of your home directory, or use the path of the executable you published. On Windows, specify the path to the `.exe` file.

```json
{
  "mcpServers": {
    "foundry-media": {
      "type": "local",
      "command": "/path/to/home/.foundry-media/bin/foundry-media",
      "args": [],
      "tools": ["*"]
    }
  }
}
```

### Registering the Source Project

To run from source with `dotnet run`, use the following configuration.

```json
{
  "mcpServers": {
    "foundry-media": {
      "type": "local",
      "command": "dotnet",
      "args": ["run", "--project", "/path/to/foundry-media-mcp/src/FoundryMediaMcp/FoundryMediaMcp.csproj"],
      "tools": ["*"]
    }
  }
}
```

### Client Requirements and Timeouts

An MCP client must attach standard input and standard output; running the server standalone in a terminal will wait for requests. Standard output is reserved exclusively for MCP messages.

To use a dedicated Speech key or a different input directory, set `SPEECH_KEY` or `FOUNDRY_MEDIA_INPUT_DIR` in `.env`. If you also specify an `env` section in the MCP configuration, non-empty values take precedence over the server's `.env` file.

Entering keys directly in user configuration may store them in plaintext. Do not share configuration files and restrict access to them. Repository-level configuration in Copilot CLI applies only in trusted Git repositories.

Image generation and speech transcription can take a long time. The server stops a request after 5 minutes. If the client stops waiting before that, the result is lost, but the request may still be billed. To prevent this, the server sends a progress notification every 10 seconds to clients that request progress updates. GitHub Copilot CLI requests them, and keeps waiting while the notifications arrive. If your client does not extend its timeout when it receives progress notifications, set the timeout to more than 5 minutes.

With `npx` or `dnx`, the first start also downloads about 10 MB. If your client stops waiting before the download finishes, run `init` or the command once in a terminal so that the server is already in the cache.

Copilot CLI's `copilot mcp add` supports millisecond timeouts such as `--timeout 360000`. Use this option with server versions up to and including `1.0.0-preview.20261230-01`, because they do not send progress notifications. The examples above do not include an explicit timeout setting. See the [CLI MCP configuration documentation](https://docs.github.com/en/copilot/how-tos/copilot-cli/customize-copilot/add-mcp-servers) for registration methods and folder trust details.
