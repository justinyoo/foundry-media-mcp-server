# Agent Plugin

The plugin adds the MCP server with its eight tools and both [skills](skills.md) to your AI agent at once. It follows the [Agent Plugins](https://agent-plugins.org/) format.

## Requirements

- One of these: [.NET SDK 10+](https://dotnet.microsoft.com/download), [Node.js 22+](https://nodejs.org/), or an [installed executable](../README.md#2-choose-how-to-run-the-server)
- Azure resources for the tools that you want to use. See the [Quickstart](../README.md#1-provision-azure-resources).

## Install

If you already registered the server or installed the skills, [replace them](#replace-an-existing-installation) first.

In GitHub Copilot CLI, add this repository as a plugin marketplace, and install the plugin from it:

```bash
copilot plugin marketplace add justinyoo/foundry-media-mcp-server
copilot plugin install foundry-media@foundry-media
```

If you have not saved your settings yet, run `init` in a terminal. It asks for your endpoints and saves them in `~/.foundry-media/.env`, which every installation method uses. It also downloads the server, so that the first session starts faster. See [Initialize settings](../README.md#3-initialize-settings) for details.

```bash
# .NET SDK
dnx foundry-media --prerelease --yes init

# Node.js
npx -y foundry-media init
```

Start a new session. To check the result, run `copilot mcp get foundry-media` and `copilot skill list` in a terminal.

### Other Clients

The repository also contains the files that these clients need:

| Client | Install | Checked |
|---|---|---|
| [Claude Code](https://code.claude.com/docs/en/discover-plugins) | `claude plugin marketplace add justinyoo/foundry-media-mcp-server`<br>`claude plugin install foundry-media@foundry-media` | Version 2.1.358 on macOS ARM64: installation, skills, and connection to the server |
| [Codex](https://developers.openai.com/codex/plugins/build) | `codex plugin marketplace add justinyoo/foundry-media-mcp-server`<br>`codex plugin add foundry-media@foundry-media` | Version 0.180.0 on macOS ARM64: installation, skills, and a simulated image request of 200 seconds |
| [Gemini CLI](https://geminicli.com/docs/extensions/) | `gemini extensions install https://github.com/justinyoo/foundry-media-mcp-server --ref main` | Version 0.74.1 on macOS ARM64: installation, skills, and connection to the server |
| [Cursor](https://cursor.com/docs/plugins) | Import the repository as a team marketplace in the dashboard, and then install **foundry-media** in **Customize** | Not checked |

Gemini CLI needs `--ref main`, because it otherwise installs the files of the latest release, which still refer to the previous version of the server. If it offers to install with `git clone`, accept.

Claude Code, Codex, and Gemini CLI were installed from GitHub, and checked without a real model. Windows and Linux were checked only with GitHub Copilot CLI. Other clients that support Agent Plugins may also work, but have not been checked.

## How the Server Starts

Each version of the plugin belongs to one version of the server. The plugin looks for that version in this order:

| Order | Method | Used when |
|---|---|---|
| 1 | Installed executable | It has the version of the plugin. The plugin looks for `foundry-media` on `PATH`, in `~/.dotnet/tools`, and in `~/.foundry-media/bin`. |
| 2 | `dnx` | The .NET SDK 10+ is installed. |
| 3 | `npx` | Node.js is installed. |
| 4 | Installed executable with another version | Neither `dnx` nor `npx` is available. |

- **Start without a download**: `dnx` and `npx` download about 10 MB when they start a new version for the first time. To install it in advance, install the version of the plugin with `npm install --global foundry-media@<version>` or `dotnet tool install --global foundry-media --version <version>`. `copilot plugin list` shows the version.
- **Blocked registry**: If the method that the plugin chose fails, for example because your company's NuGet feed does not have the package, the plugin does not try the next one. Installing the version of the plugin solves this too.
- **Your own build**: To run another version or an executable that you built, [register the server](copilot-setup.md#registering-with-github-copilot-cli) instead of using the plugin.

If the tools are missing, the client's log shows what the server needs. In GitHub Copilot CLI, the logs are in `~/.copilot/logs`.

## Update

```bash
copilot plugin update foundry-media
```

This updates the skills and the version of the server that `dnx` and `npx` start. Start a new session afterward. If you installed the executable yourself, install the new version as well.

For other clients, use `claude plugin update foundry-media@foundry-media`, `codex plugin marketplace upgrade foundry-media`, or `gemini extensions update foundry-media`.

## Remove

```bash
copilot plugin uninstall foundry-media
copilot plugin marketplace remove foundry-media
```

For other clients, use `claude plugin uninstall foundry-media@foundry-media`, `codex plugin remove foundry-media@foundry-media`, or `gemini extensions uninstall foundry-media`.

Your settings in `~/.foundry-media` and your files in `~/foundry-media` stay.

## Replace an Existing Installation

GitHub Copilot CLI accepts the plugin next to an earlier installation, but then uses only one of each:

- **MCP server**: The plugin takes precedence over a server named `foundry-media` in `~/.copilot/mcp-config.json`, including its environment variables and timeout. If you set environment variables there, save them with `init` first. Then run `copilot mcp remove foundry-media`.
- **Skills**: Skills that you installed yourself take precedence over the plugin, and `copilot plugin update` does not update them. [Remove them](skills.md#remove).
