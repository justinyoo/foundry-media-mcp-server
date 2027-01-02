# Foundry Media MCP Server

English | [한국어](localizations/ko/README.md)

[![npm version](https://img.shields.io/npm/v/foundry-media?logo=npm&label=npm)](https://www.npmjs.com/package/foundry-media)
[![npm downloads](https://img.shields.io/npm/d18m/foundry-media?logo=npm&label=npm%20downloads)](https://www.npmjs.com/package/foundry-media)
[![NuGet version](https://img.shields.io/nuget/v/foundry-media?logo=nuget&label=NuGet)](https://www.nuget.org/packages/foundry-media)
[![NuGet downloads](https://img.shields.io/nuget/dt/foundry-media?logo=nuget&label=NuGet%20downloads)](https://www.nuget.org/packages/foundry-media)
[![MCP Registry version](https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fregistry.modelcontextprotocol.io%2Fv0.1%2Fservers%2Fio.github.justinyoo%252Ffoundry-media-mcp-server%2Fversions%2Flatest&query=%24.server.version&prefix=v&logo=modelcontextprotocol&label=MCP%20Registry)](https://registry.modelcontextprotocol.io/?q=io.github.justinyoo%2Ffoundry-media-mcp-server)
[![GitHub stars](https://img.shields.io/github/stars/justinyoo/foundry-media-mcp-server?style=flat&logo=github&label=GitHub%20stars)](https://github.com/justinyoo/foundry-media-mcp-server)
[![GitHub Sponsors](https://img.shields.io/badge/GitHub%20Sponsors-Sponsor-ea4aaa?logo=githubsponsors&logoColor=white)](https://github.com/sponsors/justinyoo)

A local stdio MCP server powered by Microsoft Foundry MAI image models, fal video models on Microsoft Foundry, and Azure Speech. Generate or edit images, generate videos, synthesize or transcribe speech, and list available voices without separate skills.

## Prerequisites

- [Azure subscription](https://azure.microsoft.com/pricing/purchase-options/azure-account) for [Microsoft Foundry](https://learn.microsoft.com/azure/foundry/) access
- [Azure Developer CLI](https://learn.microsoft.com/azure/developer/azure-developer-cli/)
- [Azure CLI](https://learn.microsoft.com/cli/azure/)
- One of these, depending on [how you run the server](#2-choose-how-to-run-the-server): [Node.js 22+](https://nodejs.org/), [.NET SDK 10+](https://dotnet.microsoft.com/download), or [GitHub CLI](https://cli.github.com/)

The server runs on Windows, macOS, and Linux, on x64 and ARM64. Linux needs glibc 2.34 or later, such as Ubuntu 22.04 or Debian 12, and OpenSSL. Small container images such as `node:24-bookworm-slim` do not include OpenSSL or CA certificates, so install the packages `openssl` and `ca-certificates` there.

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

### 2. Choose how to run the server

For GitHub Copilot CLI, the [plugin](docs/plugin.md) is the quickest option. It registers the server, starts it with the .NET SDK or Node.js, and installs the [skills](#skills). If you already registered the server or installed the skills, [replace them](docs/plugin.md#replace-an-existing-installation) first. Then install the plugin:

```bash
copilot plugin marketplace add justinyoo/foundry-media-mcp-server
copilot plugin install foundry-media@foundry-media
```

After that, [save your settings](#3-initialize-settings) and skip step 4. The plugin is also available for [Claude Code, Codex, and other clients](docs/plugin.md#other-clients).

To register the server yourself, in GitHub Copilot CLI or another MCP client, choose one of the methods below.

All three methods run the same native executable and share the settings in `~/.foundry-media/.env`, so you can switch at any time.

| Method | Requires | Command |
|---|---|---|
| [npm package](https://www.npmjs.com/package/foundry-media) | Node.js 22+ | `npx -y foundry-media` |
| [NuGet package](https://www.nuget.org/packages/foundry-media) | .NET SDK 10+ | `dnx foundry-media --prerelease --yes --verbosity quiet` |
| Installed executable | GitHub CLI | `~/.foundry-media/bin/foundry-media` |

`npx` and `dnx` download the server when you first run it, so you can continue with step 3. While only preview versions are available, `dnx` needs `--prerelease`.

To use the installed executable, run the script below. It installs the latest release to `$HOME/.foundry-media/bin`.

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

```bash
cd foundry-media-mcp-server
```

Then run the command for your method:

```bash
# npm package
npx -y foundry-media init

# NuGet package
dnx foundry-media --prerelease --yes init

# Installed executable (macOS/Linux)
"$HOME/.foundry-media/bin/foundry-media" init
```

```powershell
# Installed executable (Windows)
& "$HOME/.foundry-media/bin/foundry-media.exe" init
```

By default, `init` also creates two folders. Put images and audio that you want to use in `~/foundry-media/input`, and find the results in `~/foundry-media/output`.

See [Configuration](docs/configuration.md) for all environment variables, Microsoft Entra ID RBAC prerequisites, `.env` resolution rules, and manual setup.

### 4. Register with GitHub Copilot CLI

Skip this step if you installed the plugin.

Add the server to `~/.copilot/mcp-config.json` (or run `/mcp add`). For the npm package:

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

For the NuGet package, use these values instead:

```json
"command": "dnx",
"args": ["foundry-media", "--prerelease", "--yes", "--verbosity", "quiet"],
```

See [Copilot Setup](docs/copilot-setup.md) for the installed executable, pinning a version, running from source (`dotnet run`), publishing locally, and configuring client timeouts.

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

## Skills

The tools work without skills. If your AI agent supports [Agent Skills](https://agentskills.io/), you can also install these optional ones, which guide it through tasks that need several tools:

| Skill | Purpose |
|---|---|
| [`foundry-media-generate`](skills/foundry-media-generate/) | Refine images, turn them into videos, and transcribe or narrate audio, with your approval before billable video jobs |
| [`foundry-media-setup`](skills/foundry-media-setup/) | Install, register, and set up the server, and fix missing settings, folder errors, and access failures |

The [plugin](docs/plugin.md) includes both skills. To learn how to install them separately, and how to use, update, and remove them, see [Agent Skills](docs/skills.md).

## Documentation

- [Configuration](docs/configuration.md): Environment variables, `.env` resolution order, `init` behavior, and security guidance
- [Agent Plugin](docs/plugin.md): Installing, updating, and removing the plugin, and how it starts the server
- [Copilot Setup](docs/copilot-setup.md): Copilot CLI registration for each installation method, building and publishing from source, and timeout configuration
- [Tools and Behavior](docs/tools.md): Detailed tool specifications, file and error handling, verification status, and API references
- [Agent Skills](docs/skills.md): Installing, using, updating, and removing the optional skills

## Contributing

See the [Contributing Guide](CONTRIBUTING.md) for development setup, testing, CI, and release procedures.
