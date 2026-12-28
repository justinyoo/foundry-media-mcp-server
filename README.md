# Foundry Media MCP Server

English | [한국어](localizations/ko/README.md)

A local stdio MCP server powered by Microsoft Foundry MAI image models, fal video models on Microsoft Foundry, and Azure Speech. Generate or edit images, generate videos, synthesize or transcribe speech, and list available voices without separate skills.

## Prerequisites

- [.NET SDK 11+](https://dotnet.microsoft.com/download/dotnet/11.0)
- [Azure subscription](https://azure.microsoft.com/pricing/purchase-options/azure-account) for [Microsoft Foundry](https://learn.microsoft.com/azure/foundry/) access
- [Azure Developer CLI](https://learn.microsoft.com/azure/developer/azure-developer-cli/)
- [Azure CLI](https://learn.microsoft.com/cli/azure/)
- [GitHub CLI](https://cli.github.com/)

## Quickstart

### 1. Provision Azure resources

Provision a Microsoft Foundry resource (`MAI-Image-2.7` deployment and Azure Speech) with `azd`:

```bash
azd auth login
azd init --template justinyoo/foundry-media-mcp-server --up
```

This creates the `foundry-media-mcp-server` folder, which you need again in step 3.

#### Optional: Add the video models

The video tools need fal models, which are off by default. Before you turn them on:

- **Register `Fal.EnableDeploy`**, a preview feature of your Azure subscription. You need the subscription Owner or Contributor role, and it can take up to 30 minutes. Microsoft requires it before fal models can be deployed.
- **Review the [fal Terms of Service](https://fal.ai/legal).** Deploying the models accepts them on behalf of your organization, and prompts and images are sent to fal, outside Microsoft.

```bash
az feature register --namespace Microsoft.CognitiveServices --name Fal.EnableDeploy
az feature show --namespace Microsoft.CognitiveServices --name Fal.EnableDeploy --query properties.state
```

When the state is `Registered`, deploy the models:

```bash
cd foundry-media-mcp-server
azd env set DEPLOY_FAL_VIDEO true
azd up
```

See [Deploy fal Video Models](docs/configuration.md#deploy-fal-video-models) for details.

### 2. Install the latest release

Run the script below to install the latest release of the `foundry-media` command to `$HOME/.foundry-media/bin`.

```powershell
# Windows
& { irm 'https://raw.githubusercontent.com/justinyoo/foundry-media-mcp-server/main/scripts/install.ps1' | iex }
```

```bash
# macOS/Linux
curl -fsSL https://raw.githubusercontent.com/justinyoo/foundry-media-mcp-server/main/scripts/install.sh | bash
```

### 3. Initialize settings

Run initial setup from the folder that `azd` created. `init` reads the endpoints of your `azd` environment and offers them as defaults, so you can press Enter to accept each value or type a different one. Choose API key authentication (`apikey`, default) or passwordless Microsoft Entra ID authentication (`entra`). Settings are saved to `~/.foundry-media/.env`, where the server reads them. This command does not start the MCP server or call any Azure APIs.

```powershell
# Windows
cd foundry-media-mcp-server
& "$HOME/.foundry-media/bin/foundry-media.exe" init
```

```bash
# macOS/Linux
cd foundry-media-mcp-server
"$HOME/.foundry-media/bin/foundry-media" init
```

By default, `init` also creates two folders. Put images and audio that you want to use in `~/foundry-media/input`, and find the results in `~/foundry-media/output`.

See [Configuration](docs/configuration.md) for all environment variables, Microsoft Entra ID RBAC prerequisites, `.env` resolution rules, and manual setup.

### 4. Register with GitHub Copilot CLI

Add the server to `~/.copilot/mcp-config.json` (or run `/mcp add`), replacing `/path/to/home` with the full path of your home directory (add `.exe` on Windows):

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

See [Copilot Setup](docs/copilot-setup.md) for running from source (`dotnet run`), publishing locally, and configuring client timeouts.

## Tools

| Tool | Purpose |
|---|---|
| `generate_image` | Generate a PNG image from a prompt |
| `edit_image` | Edit or combine 1–5 PNG or JPEG images and save a PNG |
| `generate_video` | Start a text-to-video or image-to-video job and return a job ID |
| `get_video_status` | Check the status of a video job |
| `download_video` | Save the MP4 of a completed video job |
| `text_to_speech` | Synthesize text to an MP3 or WAV audio file |
| `list_voices` | List available Azure Speech voices for a locale |
| `speech_to_text` | Transcribe a local audio file with Fast Transcription |

The video tools work only after you [add the video models](#optional-add-the-video-models), which requires registering `Fal.EnableDeploy` on your Azure subscription.

See [Tools and Behavior](docs/tools.md) for defaults, supported formats and limits, file path restrictions, and retry policies.

## Documentation

- [Configuration](docs/configuration.md): Environment variables, `.env` resolution order, `init` behavior, and security guidance
- [Copilot Setup](docs/copilot-setup.md): Building and publishing from source, Copilot CLI registration, and timeout configuration
- [Tools and Behavior](docs/tools.md): Detailed tool specifications, file and error handling, verification status, and API references

## Contributing

See the [Contributing Guide](CONTRIBUTING.md) for development setup, testing, CI, and release procedures.
