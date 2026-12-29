# Foundry Media Setup

English | [한국어](../../localizations/ko/skills/foundry-media-setup/README.md)

This skill helps an AI agent install and set up the [Foundry Media MCP server](../../README.md) and find out why a tool does not work. It covers:

- **Installation**: Choosing between `npx`, `dnx`, a global installation, and the install script, and registering the server in GitHub Copilot CLI
- **Settings**: The `init` command for your installation, and which settings are missing
- **Folders**: Where input files must be
- **Access**: Wrong API keys, Microsoft Entra ID sign-in, and missing roles
- **Video models**: Registering `Fal.EnableDeploy` and deploying fal models

The agent installs or registers something only after you approve the commands. The skill never asks for API keys. You enter them yourself in `init`, in your own terminal.

## Install

```sh
npx skills add justinyoo/foundry-media-mcp-server --skill foundry-media-setup
```

See [Agent Skills](../../docs/skills.md) for other ways to install, update, and remove the skill.

## Usage

```text
/foundry-media-setup Install the server and register it in Copilot CLI.
```

```text
/foundry-media-setup generate_image says that FOUNDRY_ENDPOINT is not set.
```

See [SKILL.md](SKILL.md) for the full instructions.
