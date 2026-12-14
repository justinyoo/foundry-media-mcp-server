# Foundry Media MCP Server

English | [한국어](localizations/ko/README.md)

A local stdio MCP server powered by Microsoft Foundry MAI image models and Azure Speech. Generate or edit images, synthesize or transcribe speech, and list available voices without separate skills.

## Prerequisites

- [Microsoft Foundry](https://learn.microsoft.com/azure/foundry/) ([MAI Image Models](https://learn.microsoft.com/azure/foundry/foundry-models/how-to/use-foundry-models-mai-image)): endpoint and API key
- [GitHub CLI](https://cli.github.com/): required for the release installer scripts
- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0): required only when building or running from source

## Quickstart

### 1. Install the latest release

Run the script below to install the latest release binary to `$HOME/foundry-media-mcp`.

```powershell
# Windows
& { irm 'https://raw.githubusercontent.com/justinyoo/foundry-media-mcp-server/main/scripts/install.ps1' | iex }
```

```bash
# macOS/Linux
curl -fsSL https://raw.githubusercontent.com/justinyoo/foundry-media-mcp-server/main/scripts/install.sh | bash
```

### 2. Initialize `.env`

Run initial setup using the installed executable. This command does not start the MCP server or call any Azure APIs.

```powershell
# Windows
& "$HOME/foundry-media-mcp/foundry-media-mcp.exe" init
```

```bash
# macOS/Linux
"$HOME/foundry-media-mcp/foundry-media-mcp" init
```

See [Configuration](docs/configuration.md) for all environment variables, `.env` resolution rules, and manual setup.

### 3. Register with GitHub Copilot CLI

Add the server to `~/.copilot/mcp-config.json` (or run `/mcp add`), replacing `/path/to/foundry-media-mcp/foundry-media-mcp` with the actual executable path (`.exe` on Windows):

```json
{
  "mcpServers": {
    "foundry-media": {
      "type": "local",
      "command": "/path/to/foundry-media-mcp/foundry-media-mcp",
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
| `text_to_speech` | Synthesize text to an MP3 or WAV audio file |
| `list_voices` | List available Azure Speech voices for a locale |
| `speech_to_text` | Transcribe a local audio file with Fast Transcription |

See [Tools and Behavior](docs/tools.md) for defaults, supported formats and limits, file path restrictions, and retry policies.

## Documentation

- [Configuration](docs/configuration.md): Environment variables, `.env` resolution order, `init` behavior, and security guidance
- [Copilot Setup](docs/copilot-setup.md): Building and publishing from source, Copilot CLI registration, and timeout configuration
- [Tools and Behavior](docs/tools.md): Detailed tool specifications, file and error handling, verification status, and API references

## Contributing

See the [Contributing Guide](CONTRIBUTING.md) for development setup, testing, CI, and release procedures.
