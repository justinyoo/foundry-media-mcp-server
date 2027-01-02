---
name: foundry-media-setup
description: >-
  **WORKFLOW SKILL** - Install, register, and set up the Foundry Media MCP server, and fix missing
  tools and settings, folder errors, sign-in and access failures, and video model deployment
  problems. USE FOR: first-time setup, installing foundry-media with npx, dnx, npm, dotnet tool, or
  the install script, registering it in Copilot CLI, foundry-media tools that do not appear, running
  foundry-media init, a setting that is not set, HTTP 401 or 403 from Foundry or Azure Speech,
  Microsoft Entra ID sign-in and roles, input files outside the allowed folders, Fal.EnableDeploy
  and fal model deployments. DO NOT USE FOR: creating or editing images, videos, or speech (use
  foundry-media-generate); general Azure resource management; developing or releasing the server
  itself.
metadata:
  version: "1.0.0-preview.20261230-01"
---

> [!IMPORTANT]
> Never ask for an API key in the conversation, and never read or print `~/.foundry-media/.env`.
> The user enters keys only in `foundry-media init`, in their own terminal.
>
> Do not install or register anything until the user has seen the exact commands and agreed to them.
> A request such as "install the server" is not that approval.

# Set Up Foundry Media and Fix Access Problems

Install and register the server if it is missing. Otherwise, find the setting, folder, or permission
that is wrong. Hand over the steps that only the user can do.

## Workflow

1. **Find the problem.**
   - If the `foundry-media` tools are missing, go to
     [Install and Register the Server](#install-and-register-the-server).
   - If a tool failed, look up its exact error in [Errors](#errors).
   - If there are no Azure resources yet, the user creates them first with the
     [Quickstart](https://github.com/justinyoo/foundry-media-mcp-server/blob/main/README.md#quickstart).
2. **Fix only that part.** Images, video, and speech have separate settings, and only the ones in use
   are needed. After a new installation, continue with [Save Settings with `init`](#save-settings-with-init).
3. **Restart the server.** It reads settings only when it starts, so ask the user to restart it or
   the MCP client.
4. **Check the result.** For speech, call `list_voices`. Images and video have no free check, so ask
   before you call `generate_image`, and never use `generate_video` as a test.

## Install and Register the Server

**1. Check for an existing registration.** In GitHub Copilot CLI, run `copilot mcp get foundry-media`.
It hides the values of environment variables. Never add `--json` or `--show-secrets`, because they
print the values, which can include keys.

| Result | Next step |
|---|---|
| Not found | Continue with step 2. |
| Disabled | Ask the user whether to enable it. If they agree, run `copilot mcp enable foundry-media`. |
| `Source: Plugin` | The Foundry Media plugin starts the server, so do not register or install it again. If the tools are missing, check that the .NET SDK 10+ or Node.js 22+ is installed, and ask the user to run `init` once, which downloads the server in advance. If the plugin is outdated, suggest `copilot plugin update foundry-media`. |
| Enabled, but the tools are missing | Check that the command in the result exists, and that the computer meets its requirement in step 2. `npx` and `dnx` download the server at the first start, and the client may stop waiting before the download ends. In that case, ask the user to run `init` once, which downloads the server in advance. |

**2. Choose one method.** Check `node --version`, `dotnet --list-sdks`, and `gh --version`. Unless the
user has a preference, recommend the first method in the table whose requirement is met. All methods run the same
server and share the settings, so do not install more than one.

| Method | Requires | Install command | Server command |
|---|---|---|---|
| npm package | Node.js 22+ | None | `npx -y foundry-media` |
| NuGet package | .NET SDK 10+ | None | `dnx foundry-media --prerelease --yes --verbosity quiet` |
| Install script | GitHub CLI | See below | Full path of `~/.foundry-media/bin/foundry-media`, or `foundry-media.exe` on Windows |

`npx` and `dnx` look for a new version when the server starts. If the user does not want that, install
the command with `npm install --global foundry-media` or
`dotnet tool install --global foundry-media --prerelease`. The server command is then `foundry-media`.

The install script downloads the latest release to `~/.foundry-media/bin`:

```bash
# macOS/Linux
curl -fsSL https://raw.githubusercontent.com/justinyoo/foundry-media-mcp-server/main/scripts/install.sh | bash
```

```powershell
# Windows
& { irm 'https://raw.githubusercontent.com/justinyoo/foundry-media-mcp-server/main/scripts/install.ps1' | iex }
```

If no requirement is met, let the user choose what to install. Do not install Node.js, the .NET SDK, or
GitHub CLI without the user's approval.

**3. Show the commands, and stop.** List the exact install command, if there is one, and the
registration command from step 4. Ask whether to run them, and end your turn. They change the user's
computer and MCP configuration, and the user has not seen them yet. Stop here even if tools are
approved automatically or you cannot ask a question.

After the user agrees, run exactly those commands. If a command fails or you prefer a different one, explain why,
and ask again before you run anything different.

**4. Register the server.** In GitHub Copilot CLI, put the server command after `--`. For example:

```bash
copilot mcp add foundry-media --timeout 360000 -- npx -y foundry-media
```

- `--timeout 360000` sets the client timeout to 6 minutes, because one image or transcription call can take up to 5 minutes.
- Do not pass keys with `--env`. The server reads them from the file that `init` saves.
- If `foundry-media` is already registered, the command fails. Show the current entry, and ask before
  you remove it, because that also deletes its environment variables.
- For the JSON configuration or another MCP client, see
  [Copilot Setup](https://github.com/justinyoo/foundry-media-mcp-server/blob/main/docs/copilot-setup.md#registering-with-github-copilot-cli).

## Save Settings with `init`

`init` needs an interactive terminal, so you cannot run it. Give the user the command that matches
how they run the server:

| Installation | Command |
|---|---|
| npm package | `npx -y foundry-media init` |
| NuGet package | `dnx foundry-media --prerelease --yes init` |
| Global npm or .NET tool | `foundry-media init` |
| Install script on macOS or Linux | `"$HOME/.foundry-media/bin/foundry-media" init` |
| Install script on Windows (PowerShell) | `& "$HOME/.foundry-media/bin/foundry-media.exe" init` |

- If you do not know which one applies, run `copilot mcp get foundry-media` or ask. If the
  plugin starts the server, use the npm command with Node.js, or the NuGet command with the .NET SDK.
- If the user created the resources with `azd`, tell them to run `init` in the folder that `azd`
  created. It then offers the endpoints as defaults.
- Settings are saved in `~/.foundry-media/.env`, or in the file that `FOUNDRY_MEDIA_ENV_FILE` points to.
  Environment variables override the file.

## Folders

Input files must have absolute paths inside `FOUNDRY_MEDIA_INPUT_DIR` (`~/foundry-media/input` by
default) or `FOUNDRY_MEDIA_OUTPUT_DIR` (`~/foundry-media/output` by default).

- For a file elsewhere, offer to copy it into the input folder. Copy it only if the user agrees,
  because files that the tools use are sent to Azure or fal.
- To use another folder, the user sets it in `init`. Recommend a dedicated folder, not a broad one
  such as the home directory.

## Errors

| Error | Cause and fix |
|---|---|
| `is not set`, or `Set SPEECH_ENDPOINT or SPEECH_REGION.` | A setting is missing. The user runs `init` and fills in the part they need. |
| `Check the API key, resource permissions, and region.` | In `apikey` mode, the key is wrong or belongs to another resource, or the resource does not accept API keys. The user enters the key again in `init`, or switches to `entra`. |
| `VIDEO_KEY (required with VIDEO_ENDPOINT)` | In `apikey` mode, a separate video resource needs its own key, because `FOUNDRY_API_KEY` is never sent to another resource. The user enters it in `init`. |
| `Microsoft Entra ID authentication failed.` | In `entra` mode, the server found no valid sign-in. The user runs `az login` or `azd auth login`, and sets `AZURE_TENANT_ID` if they use several tenants. |
| `Check Microsoft Entra ID sign-in, Azure RBAC roles, and custom subdomain endpoint.` | The signed-in account may not have access. Check the [roles](https://github.com/justinyoo/foundry-media-mcp-server/blob/main/docs/configuration.md#rbac-prerequisites) on the resource that was called. Video needs only **Foundry User**. New roles can take a few minutes to take effect. |
| `SPEECH_ENDPOINT must be` | `entra` mode needs a custom subdomain, such as `https://<resource>.cognitiveservices.azure.com`. `SPEECH_REGION` or a regional endpoint is not enough. An existing resource can [get a custom subdomain](https://learn.microsoft.com/azure/ai-services/cognitive-services-custom-subdomains) in the Azure portal, so do not recreate it. The name cannot be changed later. |
| `Check the endpoint and deployment name.` | The endpoint or deployment name does not match the resource. For video, see [Video Models](#video-models). |
| `Input files must be inside FOUNDRY_MEDIA_INPUT_DIR or FOUNDRY_MEDIA_OUTPUT_DIR.` | See [Folders](#folders). |
| `HTTPS requests need OpenSSL, but libssl could not be loaded.` | The Linux system or container has no OpenSSL. The user installs the packages `openssl` and `ca-certificates`, and restarts the server. |

If the client stops a long image or transcription call, update the server first. Newer versions send
progress notifications, so that clients such as GitHub Copilot CLI keep waiting. If the client still
stops the call, raise its timeout above 5 minutes. The server itself stops a request after 5 minutes.

## Video Models

The video tools work only after fal models are deployed. These steps change the subscription, so the
user decides on each one:

1. **Review the [fal Terms of Service](https://fal.ai/legal).** Deploying a model accepts them on
   behalf of the organization, and prompts and images leave Microsoft.
2. **Register the `Fal.EnableDeploy` preview feature** as a subscription Owner or Contributor.
   Registration can take up to 30 minutes.
3. **Deploy only the models they need**, with `azd` or in the Foundry portal. See
   [Deploy fal Video Models](https://github.com/justinyoo/foundry-media-mcp-server/blob/main/docs/configuration.md#deploy-fal-video-models)
   for the commands.
4. **Save the settings.** If the models are in a separate resource, the user sets `VIDEO_ENDPOINT` in
   `init`, and in `apikey` mode also `VIDEO_KEY`. `init` does not ask for deployment names. If they differ
   from the defaults, the user adds the
   [`FAL_*_DEPLOYMENT` settings](https://github.com/justinyoo/foundry-media-mcp-server/blob/main/docs/configuration.md#video-api)
   to the settings file.

## Safety

- If the user pastes a key, do not repeat or save it. Recommend replacing it with a new one.
- Do not install anything, change the MCP configuration, sign in, assign roles, register features, or
  deploy resources without the user's approval.

## Exit Criteria

- The server is registered once, with a method that works on the user's computer.
- The cause is identified, and the user has the exact command to run or setting to change.
- The failed tool works after a restart, or the remaining step is explained.
- No key or `.env` content appeared in the conversation.
