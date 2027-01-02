# Foundry Media MCP Server

<!-- mcp-name: io.github.justinyoo/foundry-media-mcp-server -->

A local [Model Context Protocol](https://modelcontextprotocol.io/) (MCP) server for Microsoft Foundry and Azure Speech. AI clients such as GitHub Copilot CLI use it to generate and edit images, generate videos, synthesize speech, and transcribe audio files.

## Requirements

- [.NET SDK](https://dotnet.microsoft.com/download) 10 or later
- Windows, macOS, or Linux on x64 or ARM64. Linux needs glibc 2.34 or later, such as Ubuntu 22.04 or Debian 12, and OpenSSL. Small container images may need the packages `openssl` and `ca-certificates`. Alpine Linux is not supported.
- An Azure subscription with a Microsoft Foundry resource. See [Provision Azure resources](https://github.com/justinyoo/foundry-media-mcp-server/blob/main/README.md#1-provision-azure-resources) to create one with a single command.

## Get Started

### 1. Save Your Settings

Run `init` in a terminal and enter the endpoints of your Azure resources. It supports API keys and passwordless Microsoft Entra ID authentication, and saves the settings to `~/.foundry-media/.env`.

```bash
dnx foundry-media --prerelease --yes init
```

### 2. Add the Server to Your MCP Client

For GitHub Copilot CLI, install the [plugin](https://github.com/justinyoo/foundry-media-mcp-server/blob/main/docs/plugin.md), which adds the server and skills for media tasks and setup:

```bash
copilot plugin marketplace add justinyoo/foundry-media-mcp-server
copilot plugin install foundry-media@foundry-media
```

To add only the server, add this to `~/.copilot/mcp-config.json` instead:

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

- `--prerelease` is required while only preview versions are available. To keep a specific version, replace `"foundry-media", "--prerelease"` with `"foundry-media@<version>"`.
- `--verbosity quiet` keeps `dnx` messages out of standard output, which is reserved for MCP messages.

Image generation and transcription can take several minutes, so set a client timeout of more than 5 minutes. See [Copilot Setup](https://github.com/justinyoo/foundry-media-mcp-server/blob/main/docs/copilot-setup.md) for details.

## Install the Command

`dnx` needs no separate installation. If you prefer an installed `foundry-media` command:

```bash
dotnet tool install --global foundry-media --prerelease
foundry-media init
```

Then use `foundry-media` as `command` and `[]` as `args` in the MCP configuration. Run `dotnet tool update --global foundry-media --prerelease` to update, and `dotnet tool uninstall --global foundry-media` to remove it.

## Tools

| Tool | Purpose |
|---|---|
| `generate_image` | Generate a PNG image from a prompt |
| `edit_image` | Edit or combine 1–5 PNG or JPEG images |
| `generate_video` | Start a text-to-video or image-to-video job |
| `get_video_status` | Check the status of a video job |
| `download_video` | Save the MP4 of a completed video job |
| `text_to_speech` | Synthesize text to an MP3 or WAV file |
| `list_voices` | List the Azure Speech voices for a locale |
| `speech_to_text` | Transcribe a local audio file |

Generated files are saved in `~/foundry-media/output`, and input files are read from `~/foundry-media/input`. You can change both folders. Calls to Azure can incur charges, and the video tools need [additional models](https://github.com/justinyoo/foundry-media-mcp-server/blob/main/docs/configuration.md#deploy-fal-video-models).

## Documentation

- [Configuration](https://github.com/justinyoo/foundry-media-mcp-server/blob/main/docs/configuration.md)
- [Tools and Behavior](https://github.com/justinyoo/foundry-media-mcp-server/blob/main/docs/tools.md)
- [Agent Skills](https://github.com/justinyoo/foundry-media-mcp-server/blob/main/docs/skills.md), optional guidance for tasks that need several tools
- [Changelog](https://github.com/justinyoo/foundry-media-mcp-server/blob/main/CHANGELOG.md)
- [Report an issue](https://github.com/justinyoo/foundry-media-mcp-server/issues)

The same server is available as an [npm package](https://www.npmjs.com/package/foundry-media). Both read `~/.foundry-media/.env`, so you can switch without repeating the setup.

Licensed under the [MIT License](https://github.com/justinyoo/foundry-media-mcp-server/blob/main/LICENSE).
