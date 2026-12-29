---
name: foundry-media-setup
description: >-
  **WORKFLOW SKILL** - Set up the Foundry Media MCP server and fix missing settings, file folder
  errors, sign-in and access failures, and video model deployment problems. USE FOR: running
  foundry-media init, first-time setup, a setting that is not set, HTTP 401 or 403 from Foundry or
  Azure Speech, Microsoft Entra ID sign-in and roles, input files outside the allowed folders,
  Fal.EnableDeploy and fal model deployments. DO NOT USE FOR: creating or editing images, videos, or
  speech (use foundry-media-generate), general Azure resource management, developing or releasing
  the server itself.
metadata:
  version: "1.0.0"
---

> [!IMPORTANT]
> Never ask for an API key in the conversation, and never read or print `~/.foundry-media/.env`.
> The user enters keys only in `foundry-media init`, in their own terminal.

# Set Up Foundry Media and Fix Access Problems

Find the one setting, folder, or permission that is wrong, and hand over the steps that only the user
can do.

## Workflow

1. **Find the problem.** Use the exact error of the failed tool, and look it up in
   [Errors](#errors). If the tools are missing, the server is not registered: follow
   [Copilot Setup](https://github.com/justinyoo/foundry-media-mcp-server/blob/main/docs/copilot-setup.md#registering-with-github-copilot-cli).
   If there are no Azure resources yet, start with the
   [Quickstart](https://github.com/justinyoo/foundry-media-mcp-server/blob/main/README.md#quickstart).
2. **Fix only that part.** Images, video, and speech have separate settings, and only the ones in use
   are needed.
3. **Restart the server.** It reads settings only when it starts, so ask the user to restart it or
   the MCP client.
4. **Check the result.** For speech, call `list_voices`. Images and video have no free check, so ask
   before you call `generate_image`, and never use `generate_video` as a test.

## Save Settings with `init`

`init` needs an interactive terminal, so you cannot run it. Give the user the command for the way
they run the server:

| Installation | Command |
|---|---|
| npm package | `npx -y foundry-media init` |
| NuGet package | `dnx foundry-media --prerelease --yes init` |
| Installed command | `foundry-media init` |
| Install script on macOS or Linux | `"$HOME/.foundry-media/bin/foundry-media" init` |
| Install script on Windows (PowerShell) | `& "$HOME/.foundry-media/bin/foundry-media.exe" init` |

- If you do not know which one applies, ask. The MCP configuration shows it in `command` and `args`,
  but do not print the `env` section, because it can contain keys.
- If the user created the resources with `azd`, tell them to run `init` in that folder. It then
  offers the endpoints as defaults.
- Settings are saved in `~/.foundry-media/.env`, or in the file that `FOUNDRY_MEDIA_ENV_FILE` names.
  Environment variables override the file.

## Folders

Input files must have absolute paths inside `FOUNDRY_MEDIA_INPUT_DIR` (`~/foundry-media/input` by
default) or `FOUNDRY_MEDIA_OUTPUT_DIR` (`~/foundry-media/output` by default).

- For a file elsewhere, offer to copy it into the input folder. Copy it only if the user agrees,
  because files in use are sent to Azure or fal.
- To use another folder, the user sets it in `init`. Recommend a dedicated folder, not a broad one
  such as the home directory.

## Errors

| Error | Cause and fix |
|---|---|
| `is not set`, or `Set SPEECH_ENDPOINT or SPEECH_REGION.` | A setting is missing. The user runs `init` and fills in the part they need. |
| `Check the API key, resource permissions, and region.` | In `apikey` mode, the key is wrong, belongs to another resource, or API keys are disabled on the resource. The user enters the key again in `init`, or switches to `entra`. |
| `VIDEO_KEY (required with VIDEO_ENDPOINT)` | In `apikey` mode, a separate video resource needs its own key, because `FOUNDRY_API_KEY` is never sent to another resource. The user enters it in `init`. |
| `Microsoft Entra ID authentication failed.` | In `entra` mode, nobody is signed in. The user runs `az login` or `azd auth login`, and sets `AZURE_TENANT_ID` if they use several tenants. |
| `Check Microsoft Entra ID sign-in, Azure RBAC roles, and custom subdomain endpoint.` | The account has no access. Check the [roles](https://github.com/justinyoo/foundry-media-mcp-server/blob/main/docs/configuration.md#rbac-prerequisites) on the resource that was called. Video needs only **Foundry User**. New roles can take a few minutes to work. |
| `SPEECH_ENDPOINT must be` | `entra` mode needs a custom subdomain, such as `https://<resource>.cognitiveservices.azure.com`. `SPEECH_REGION` or a regional endpoint is not enough. |
| `Check the endpoint and deployment name.` | The endpoint or deployment name does not match the resource. For video, see [Video Models](#video-models). |
| `Input files must be inside FOUNDRY_MEDIA_INPUT_DIR or FOUNDRY_MEDIA_OUTPUT_DIR.` | See [Folders](#folders). |

If a long image or transcription call stops in the client, raise the client timeout to more than 5
minutes, which is the limit of the server.

## Video Models

The video tools work only after fal models are deployed. These steps change the subscription, so the
user decides on each one:

1. **Review the [fal Terms of Service](https://fal.ai/legal).** Deploying a model accepts them on
   behalf of the organization, and prompts and images leave Microsoft.
2. **Register the `Fal.EnableDeploy` preview feature** as a subscription Owner or Contributor. It can
   take up to 30 minutes.
3. **Deploy only the models they need**, with `azd` or in the Foundry portal. See
   [Deploy fal Video Models](https://github.com/justinyoo/foundry-media-mcp-server/blob/main/docs/configuration.md#deploy-fal-video-models)
   for the commands.
4. **Save the settings.** If the models are in a separate resource, set `VIDEO_ENDPOINT` in `init`,
   and also `VIDEO_KEY` in `apikey` mode. `init` does not ask for deployment names. If they differ
   from the defaults, the user adds the
   [`FAL_*_DEPLOYMENT` settings](https://github.com/justinyoo/foundry-media-mcp-server/blob/main/docs/configuration.md#video-api)
   to the file.

## Safety

- If the user pastes a key, do not repeat or save it. Recommend replacing it with a new one.
- Do not sign in, assign roles, register features, or deploy resources without the user's approval.

## Exit Criteria

- The cause is identified, and the user has the exact command or setting to change.
- The failed tool works after a restart, or the remaining step is explained.
- No key or `.env` content appeared in the conversation.
