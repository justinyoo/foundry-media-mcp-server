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

The published executable is located at `artifacts/publish/<RID>/fmmcp` (with a `.exe` extension on Windows).

Self-published executables can also be configured using the `init` argument. Do not pass `init` when registering the server with an MCP client.

See the [Contributing Guide](../CONTRIBUTING.md#native-aot-publishing) for Native AOT publishing prerequisites and testing instructions.

## Upgrading from `foundry-media-mcp`

Earlier versions installed the `foundry-media-mcp` command in `~/foundry-media-mcp` and read `.env` from the same folder. To upgrade:

1. Install or publish `fmmcp`, then run `fmmcp init`. It starts from your earlier settings and saves them to `~/.fmmcp/.env`.
2. Change `command` in your MCP configuration to the path of `fmmcp`.
3. Delete `~/foundry-media-mcp`. Its `.env` can contain API keys.

## Registering with GitHub Copilot CLI

You can edit GitHub Copilot CLI's user configuration at `~/.copilot/mcp-config.json` directly or enter the server and environment variables using the `/mcp add` form. The configuration is saved so you do not need to re-enter it on every run.

### Registering the AOT Binary

When registering the native binary, replace `/path/to/home` below with the full path of your home directory, or use the path of the executable you published. On Windows, specify the path to the `.exe` file. The server reads settings from `~/.fmmcp/.env`.

```json
{
  "mcpServers": {
    "foundry-media": {
      "type": "local",
      "command": "/path/to/home/.fmmcp/bin/fmmcp",
      "args": [],
      "tools": ["*"]
    }
  }
}
```

### Registering the Source Project

To run from source with `dotnet run`, use the following configuration. The server reads settings from `~/.fmmcp/.env`.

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

To use a dedicated Speech key or a separate input directory, set `SPEECH_KEY` or `INPUT_ROOT` in `.env`. If you also specify an `env` section in the MCP configuration, non-empty values take precedence over the server's `.env` file.

Entering keys directly in user configuration may store them in plaintext. Do not share configuration files and restrict access to them. Repository-level configuration in Copilot CLI applies only in trusted Git repositories.

Image generation and speech transcription can take a long time. The server's overall request timeout is 5 minutes, so configure the client timeout with extra headroom.

Copilot CLI's `copilot mcp add` supports millisecond timeouts such as `--timeout 360000`. The examples above do not include an explicit timeout setting. See the [CLI MCP configuration documentation](https://docs.github.com/en/copilot/how-tos/copilot-cli/customize-copilot/add-mcp-servers) for registration methods and folder trust details.
