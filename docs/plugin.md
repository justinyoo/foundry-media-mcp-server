# Agent Plugin

The plugin adds the MCP server, with its eight tools, and both [skills](skills.md) to your AI agent in one installation. It follows the [Agent Plugins](https://agent-plugins.org/) format.

## Requirements

- One of these: [.NET SDK 10+](https://dotnet.microsoft.com/download), [Node.js 22+](https://nodejs.org/), or an [installed executable](../README.md#2-choose-how-to-run-the-server)
- Azure resources for the tools that you want to use. See the [Quickstart](../README.md#1-provision-azure-resources).

## Install

If you already registered the server or installed the skills, [replace them](#replace-an-existing-installation) first.

In GitHub Copilot CLI, add this repository as a plugin marketplace, and then install the plugin from it:

```bash
copilot plugin marketplace add justinyoo/foundry-media-mcp-server
copilot plugin install foundry-media@foundry-media
```

If you have not saved your settings yet, run `init` in a terminal. It asks for your settings, such as the endpoints, and saves them in `~/.foundry-media/.env`, which every installation method uses. It also downloads the server, so that your first session starts faster. For details, see [Initialize settings](../README.md#3-initialize-settings).

```bash
# .NET SDK
dnx foundry-media --prerelease --yes init

# Node.js
npx -y foundry-media init
```

Then start a new session. To check the installation, run `copilot mcp get foundry-media` and `copilot skill list` in a terminal.

### Other Clients

The repository also contains the plugin files for these clients:

| Client | Installation | What was checked |
|---|---|---|
| [Claude Code](https://code.claude.com/docs/en/discover-plugins) | `claude plugin marketplace add justinyoo/foundry-media-mcp-server`<br>`claude plugin install foundry-media@foundry-media` | Version 2.1.358 on macOS ARM64: installation, skills, and connection to the server |
| [Codex](https://developers.openai.com/codex/plugins/build) | `codex plugin marketplace add justinyoo/foundry-media-mcp-server`<br>`codex plugin add foundry-media@foundry-media` | Version 0.180.0 on macOS ARM64: installation, skills, and a simulated image request of 200 seconds |
| [Gemini CLI](https://geminicli.com/docs/extensions/) | `gemini extensions install https://github.com/justinyoo/foundry-media-mcp-server --ref main` | Version 0.74.1 on macOS ARM64: installation, skills, and connection to the server |
| [Cursor](https://cursor.com/docs/plugins) | In the dashboard, import the repository as a team marketplace. Then install **foundry-media** in **Customize**. | Not checked |

For Gemini CLI, `--ref main` is required. Without it, Gemini CLI installs the files from the latest release, which still refer to the previous version of the server. If Gemini CLI offers to install with `git clone` instead, accept the offer.

In Claude Code, Codex, and Gemini CLI, the plugin was installed from GitHub and checked without a real model. On Windows and Linux, it was checked only in GitHub Copilot CLI. It may also work in other clients that support Agent Plugins, but this has not been checked.

## How the Server Starts

Each version of the plugin is made for one version of the server. The plugin starts the server with the first method in this table that applies:

| Order | Method | When it applies |
|---|---|---|
| 1 | Installed executable | Its version is the same as that of the plugin. The plugin looks for `foundry-media` on `PATH`, then in `~/.dotnet/tools`, and then in `~/.foundry-media/bin`. |
| 2 | `dnx` | .NET SDK 10+ is installed. |
| 3 | `npx` | Node.js is installed. |
| 4 | Installed executable with a different version | Neither `dnx` nor `npx` is available. |

- **Start without a download**: `dnx` and `npx` download about 10 MB when they start a new version for the first time. To avoid this, install the server in advance, in the same version as the plugin. Run `npm install --global foundry-media@<version>` or `dotnet tool install --global foundry-media --version <version>`. To find the version of the plugin, run `copilot plugin list`.
- **Blocked registry**: If the chosen method fails, the plugin does not try the next one. For example, `dnx` fails if your company's NuGet feed does not have the package. Installing the server in the same version as the plugin also solves this problem.
- **Your own build**: To run a different version or an executable that you built, [register the server yourself](copilot-setup.md#registering-with-github-copilot-cli) instead of using the plugin.

If the tools are missing, check the log of your client to see what the server needs. GitHub Copilot CLI saves its logs in `~/.copilot/logs`.

## Update

```bash
copilot plugin update foundry-media
```

This updates the skills and the version of the server that `dnx` and `npx` start. Start a new session afterward. If you installed the executable yourself, also install its new version.

For other clients, use `claude plugin update foundry-media@foundry-media`, `codex plugin marketplace upgrade foundry-media`, or `gemini extensions update foundry-media`.

## Remove

```bash
copilot plugin uninstall foundry-media
copilot plugin marketplace remove foundry-media
```

For other clients, use `claude plugin uninstall foundry-media@foundry-media`, `codex plugin remove foundry-media@foundry-media`, or `gemini extensions uninstall foundry-media`.

Your settings in `~/.foundry-media` and your files in `~/foundry-media` are not removed.

## Replace an Existing Installation

You can install the plugin in GitHub Copilot CLI without removing an earlier installation. However, Copilot CLI then uses only one of the two servers, and only one copy of each skill:

- **MCP server**: The plugin takes precedence over a server named `foundry-media` in `~/.copilot/mcp-config.json`, and the environment variables and timeout of that server no longer apply. If you set environment variables there, first save them in `~/.foundry-media/.env`. `init` asks for most of them, but you need to add `FAL_*_DEPLOYMENT` settings to the file yourself. Then run `copilot mcp remove foundry-media`.
- **Skills**: Skills that you installed yourself take precedence over those in the plugin, and `copilot plugin update` does not update them. [Remove them](skills.md#remove) so that the skills in the plugin are used.
