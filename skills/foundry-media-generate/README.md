# Foundry Media Generate

English | [한국어](../../localizations/ko/skills/foundry-media-generate/README.md)

This skill guides an AI agent through image, video, and speech tasks that need several tools of the [Foundry Media MCP server](../../README.md). It covers:

- **Images**: Refining an image step by step, using transparent backgrounds, and choosing clear file names
- **Video**: Choosing a model, getting your approval for all clips and their settings before any video is billed, and recovering from a timeout without automatically starting another billable job
- **Speech**: Choosing a voice and splitting narration that approaches the 10-minute limit
- **Combined tasks**: Turning a storyboard into video, and narrating a summary or translation of a recording

The MCP server must be registered first. If a setting or permission is missing, use [`foundry-media-setup`](../foundry-media-setup/README.md).

## Install

```sh
npx skills add justinyoo/foundry-media-mcp-server --skill foundry-media-generate
```

See [Agent Skills](../../docs/skills.md) for other installation methods, and for how to update or remove the skill.

## Usage

```text
/foundry-media-generate Turn this storyboard into three 9:16 clips for a product teaser.
```

See [SKILL.md](SKILL.md) for the full instructions.
