# Agent Skills

The MCP server works without skills. These optional [Agent Skills](https://agentskills.io/) tell an AI agent how to combine the tools, when to ask for your approval, and how to recover from errors.

| Skill | Use it to | Not needed for |
|---|---|---|
| [`foundry-media-generate`](../skills/foundry-media-generate/README.md) | Refine images, turn images or storyboards into video, transcribe and narrate audio | A single image, voice list, or transcript |
| [`foundry-media-setup`](../skills/foundry-media-setup/README.md) | Install, register, and set up the server, and fix missing settings, folder errors, and access failures | A server that already works |

`foundry-media-generate` asks for your approval before it starts video jobs. It shows all clips with their model, length, and resolution, and you approve the list once. Changes, extra clips, and new attempts need another approval.

`foundry-media-setup` installs and registers the server only after you approve the commands. It never asks for API keys. You enter them in `init`, in your own terminal.

## Install

The [plugin](plugin.md) installs both skills together with the MCP server. To install the skills without that plugin, follow this section.

The skills use the tools of the MCP server. You can register the server yourself with [Copilot Setup](copilot-setup.md#registering-with-github-copilot-cli), or install the skills first and let `foundry-media-setup` guide the agent through it.

Use only one of the following methods, so that the same skill is not installed twice.

### Skills CLI

This works with GitHub Copilot and [many other agents](https://github.com/vercel-labs/skills#supported-agents), and requires [Node.js](https://nodejs.org/). Run it in the project where you want to use the skills:

```bash
npx skills add justinyoo/foundry-media-mcp-server --skill '*' --agent github-copilot
```

- Add `--global` to install the skills for all your projects.
- To install only one skill, replace `'*'` with its name.
- For another agent, change the value of `--agent`.

### GitHub Copilot CLI

This does not need Node.js. Each skill is a single file, so you can add it by URL:

```bash
copilot skill add https://raw.githubusercontent.com/justinyoo/foundry-media-mcp-server/main/skills/foundry-media-generate/SKILL.md
copilot skill add https://raw.githubusercontent.com/justinyoo/foundry-media-mcp-server/main/skills/foundry-media-setup/SKILL.md
```

The skills are saved in `~/.copilot/skills` and apply to all your projects. Add `--project` to save them in `.github/skills` of the current project instead.

### One Skill as a Plugin

In GitHub Copilot CLI, you can also install each skill as a separate plugin, and later update it with one command. For example, install `foundry-media-generate`:

```bash
copilot plugin marketplace add justinyoo/foundry-media-mcp-server
copilot plugin install foundry-media-generate@foundry-media
```

To install the other skill, use `foundry-media-setup@foundry-media`. Each of these plugins contains only the skill, so you need to register the MCP server yourself. Do not combine them with the `foundry-media` plugin. It already includes both skills, so the same skill would appear twice.

## Use

Start a new session, and run `copilot skill list` in a terminal to check that the skills are available. The agent chooses a skill when your request matches it. You can also name the skill yourself:

```text
/foundry-media-generate Turn this storyboard into three 9:16 clips for a product teaser.
```

```text
/foundry-media-generate Transcribe meeting.mp3 and narrate a short English summary.
```

```text
/foundry-media-setup Install the server and register it in Copilot CLI.
```

```text
/foundry-media-setup generate_image says that FOUNDRY_ENDPOINT is not set.
```

## Update

With the skills CLI:

```bash
npx skills update foundry-media-generate foundry-media-setup
```

With GitHub Copilot CLI, [remove](#remove) the skills and add them again.

If you installed a skill as a plugin, run `copilot plugin update` with the name of the plugin:

```bash
copilot plugin update foundry-media-generate
```

## Remove

With the skills CLI:

```bash
npx skills remove foundry-media-generate foundry-media-setup
```

With GitHub Copilot CLI:

```bash
copilot skill remove foundry-media-generate
copilot skill remove foundry-media-setup
```

If you installed a skill as a plugin, run `copilot plugin uninstall` with the name of the plugin:

```bash
copilot plugin uninstall foundry-media-generate
```

Removing the skills does not affect the MCP server or its settings.
