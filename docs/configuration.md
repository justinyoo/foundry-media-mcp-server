# Configuration

## Environment Variables

### Authentication

| Variable | Description |
|---|---|
| `FOUNDRY_AUTH_MODE` | Authentication mode: `apikey` (default) or `entra` (Microsoft Entra ID passwordless) |
| `AZURE_TENANT_ID` | Optional Microsoft Entra tenant ID or domain passed to CLI credentials in `entra` mode (and used by `EnvironmentCredential` when set in the process environment) |

### Image API

| Variable | Description |
|---|---|
| `FOUNDRY_ENDPOINT` | Image API endpoint. Also used for the Video API when `VIDEO_ENDPOINT` is not set. Example: `https://<resource>.services.ai.azure.com` |
| `FOUNDRY_API_KEY` | Image API key (`apikey` mode). Also used for Speech APIs when `SPEECH_KEY` is not set, and for the Video API when neither `VIDEO_ENDPOINT` nor `VIDEO_KEY` is set. Unused when `FOUNDRY_AUTH_MODE=entra` |
| `MAI_IMAGE_DEPLOYMENT` | Image model deployment name. Defaults to `MAI-Image-2.7` |

### Video API

| Variable | Description |
|---|---|
| `VIDEO_ENDPOINT` | Endpoint of the Foundry resource with the fal deployments. Defaults to `FOUNDRY_ENDPOINT`. Example: `https://<resource>.services.ai.azure.com` |
| `VIDEO_KEY` | Video API key (`apikey` mode). Required when `VIDEO_ENDPOINT` is set, so that `FOUNDRY_API_KEY` is never sent to another resource. Otherwise falls back to `FOUNDRY_API_KEY`. Unused when `FOUNDRY_AUTH_MODE=entra` |
| `FAL_KLING_V3_PRO_DEPLOYMENT` | Kling v3 Pro deployment name. Defaults to `Fal-Kling-V3-Pro` |
| `FAL_LTX_2_5_FAST_DEPLOYMENT` | LTX 2.5 Fast deployment name. Defaults to `Fal-LTX-2.5-Fast` |
| `FAL_LTX_2_5_PRO_DEPLOYMENT` | LTX 2.5 Pro deployment name. Defaults to `Fal-LTX-2.5-Pro` |
| `FAL_MINIMAX_H3_MAX_DEPLOYMENT` | MiniMax H3 Max deployment name. Defaults to `Fal-MiniMax-H3-Max` |
| `FAL_MINIMAX_H3_MAX_TURBO_DEPLOYMENT` | MiniMax H3 Max Turbo deployment name. Defaults to `Fal-MiniMax-H3-Max-Turbo` |

Before using the video tools:

- Review the [fal Terms of Service](https://fal.ai/legal). fal runs these preview models outside Microsoft, so prompts and input images leave Microsoft and your Microsoft customer agreements do not cover them. Deploying a model accepts the terms on behalf of your organization.
- Register the `Fal.EnableDeploy` preview feature as a subscription Owner or Contributor. It can take up to 30 minutes.
- Deploy the models you want to use, either [with `azd`](#deploy-fal-video-models) or in the Foundry portal. You only need deployments for the models you call. See [Fal models on Microsoft Foundry](https://learn.microsoft.com/azure/foundry/how-to/fal-ai-models/enable-fal-models).

### Speech API

| Variable | Description |
|---|---|
| `SPEECH_ENDPOINT` | Speech custom subdomain endpoint. Required when `FOUNDRY_AUTH_MODE=entra`. Example: `https://<resource>.cognitiveservices.azure.com` |
| `SPEECH_REGION` | Azure region used when `SPEECH_ENDPOINT` is not set (`apikey` mode only). Not supported alone when `FOUNDRY_AUTH_MODE=entra`. Example: `koreacentral` |
| `SPEECH_KEY` | Speech API key (`apikey` mode). Falls back to `FOUNDRY_API_KEY` if omitted. Unused when `FOUNDRY_AUTH_MODE=entra` |
| `SPEECH_RESOURCE_ID` | Optional Azure Cognitive Services account ARM resource ID for Speech TTS `aad#<resourceId>#<token>` Bearer format in `entra` mode. Example: `/subscriptions/<id>/resourceGroups/<rg>/providers/Microsoft.CognitiveServices/accounts/<name>` |

### File Paths and Configuration

| Variable | Description |
|---|---|
| `FOUNDRY_MEDIA_OUTPUT_DIR` | Absolute path to the output directory, or a path that starts with a [home directory expression](#home-directory-expressions). Defaults to `~/foundry-media/output` |
| `FOUNDRY_MEDIA_INPUT_DIR` | Directory that input files are read from, in addition to `FOUNDRY_MEDIA_OUTPUT_DIR`. Accepts the same kinds of path. Defaults to `~/foundry-media/input` |
| `FOUNDRY_MEDIA_ENV_FILE` | Optional absolute path to the `.env` file to read. When set, default locations are not searched |

Input files are sent to Azure or fal when you use them, so choose a dedicated `FOUNDRY_MEDIA_INPUT_DIR` instead of a broad one such as your home directory.

#### Home Directory Expressions

`FOUNDRY_MEDIA_OUTPUT_DIR` and `FOUNDRY_MEDIA_INPUT_DIR` can start with `~`, `$HOME`, `${HOME}`, `%USERPROFILE%`, or `$env:USERPROFILE`, for example `~/videos`. All of them work on every operating system and are replaced with the absolute path of your home directory. Other variables, `~name`, and relative paths are not supported.

## Microsoft Entra ID (Passwordless) Authentication

Set `FOUNDRY_AUTH_MODE=entra` to authenticate with Microsoft Entra ID (`Authorization: Bearer <token>`) instead of plaintext API keys. This works even when the Azure resource sets `disableLocalAuth: true`.

### Credential Chain

Because the server runs over `stdio`, it uses a lightweight, non-interactive `ChainedTokenCredential` without browser popups, evaluated in this order:

1. **`EnvironmentCredential`**: Reads service principal credentials from process environment variables (`AZURE_TENANT_ID`, `AZURE_CLIENT_ID`, and `AZURE_CLIENT_SECRET` or `AZURE_CLIENT_CERTIFICATE_PATH`).
2. **`AzureCliCredential`**: Uses an active `az login` session (honoring `AZURE_TENANT_ID` when set).
3. **`AzureDeveloperCliCredential`**: Uses an active `azd auth login` session (honoring `AZURE_TENANT_ID` when set).

Tokens are cached in memory per OAuth scope (`https://cognitiveservices.azure.com/.default` for MAI Image, fal video, and Azure Speech REST APIs) and refreshed ahead of expiration.

### RBAC Prerequisites

Assign the following Azure data-plane roles to the signed-in user or service principal on the Microsoft Foundry / Cognitive Services account (`azd up` assigns all three automatically when `AZURE_PRINCIPAL_ID` is set):

- **Foundry User** (formerly **Azure AI User**, `53ca6127-db72-4b80-b1b0-d745d6d5456d`)
- **Cognitive Services User** (`a97b65f3-24c7-4388-baec-2e87135dc908`)
- **Cognitive Services Speech User** (`f2dc8367-1007-4938-bd23-fe263f013447`)

The video tools need only **Foundry User**. If `VIDEO_ENDPOINT` points to a separate resource, assign the role there too.

### Speech Custom Subdomain and `SPEECH_RESOURCE_ID`

- Microsoft Entra ID for Speech APIs requires a custom subdomain endpoint in `SPEECH_ENDPOINT` (such as `https://<resource>.cognitiveservices.azure.com`). Configuring only `SPEECH_REGION` or a regional host (`*.api.cognitive.microsoft.com`, `*.tts.speech.microsoft.com`, `*.stt.speech.microsoft.com`) returns an error in `entra` mode.
- Fast Transcription (`speech_to_text`) and MAI Image tools always send `Authorization: Bearer <token>`.
- For Speech TTS (`text_to_speech`, `list_voices`), the server sends `Authorization: Bearer <token>` by default. If your Speech TTS resource requires the `aad#` composite token format documented in the Azure Speech REST reference, set `SPEECH_RESOURCE_ID` to the account's ARM resource ID; the server will then send `Authorization: Bearer aad#<resourceId>#<token>` for TTS requests.

## Provisioning Azure Resources with `azd`

Use [Azure Developer CLI (`azd`)](https://learn.microsoft.com/azure/developer/azure-developer-cli/) with `azure.yaml` and the Bicep templates under `infra/` to provision the required Azure resources. Because the MCP server runs locally over `stdio`, `azd up` (or `azd provision`) creates infrastructure only and deploys no Azure hosting service.

### Prerequisites

- A **paid Azure subscription** (MAI image models have `0` RPM quota on Free Tier 0)
- **Owner** or **User Access Administrator** role on the target subscription or resource group (required to create data-plane RBAC assignments)
- [Azure Developer CLI (`azd`)](https://learn.microsoft.com/azure/developer/azure-developer-cli/install-azd) and [Azure CLI (`az`)](https://learn.microsoft.com/cli/azure/install-azure-cli)

### Provisioned Resources

`azd up` creates these resources in `rg-<environmentName>` (`AZURE_LOCATION`):

- **Microsoft Foundry account** (`Microsoft.CognitiveServices/accounts`, `kind: 'AIServices'`, `S0`, `allowProjectManagement: true`, custom subdomain, system-assigned managed identity) for both MAI Image and Azure Speech APIs
- **Default Foundry project** (`Microsoft.CognitiveServices/accounts/projects`, system-assigned managed identity) granted **Foundry User** on the account
- **Image model deployment** (`Microsoft.CognitiveServices/accounts/deployments`): `MAI-Image-2.7` (`format: 'Microsoft'`, `version: '2026-11-02'`, `GlobalStandard`, capacity `1`)
- **Data-plane RBAC for `AZURE_PRINCIPAL_ID`**: **Foundry User** (`53ca6127-db72-4b80-b1b0-d745d6d5456d`), **Cognitive Services User** (`a97b65f3-24c7-4388-baec-2e87135dc908`), and **Cognitive Services Speech User** (`f2dc8367-1007-4938-bd23-fe263f013447`)

When `DEPLOY_FAL_VIDEO=true`, it also creates a second Foundry account and project in `eastus2` with the five fal video models. See [Deploy fal Video Models](#deploy-fal-video-models).

### Supported Regions

`AZURE_LOCATION` is limited to regions supporting `MAI-Image-2.7`, Neural TTS, and Fast Transcription together: `eastus`, `swedencentral`, `westeurope`, and `westus`. Verify model availability in your subscription with `az cognitiveservices model list --location <region>`.

### Provision and Customize Parameters

Initialize and provision with defaults:

```bash
azd auth login
azd init --template justinyoo/foundry-media-mcp-server --up
```

To customize parameters before provisioning, initialize without `--up`, set variables with `azd env set`, then run `azd up`:

```bash
azd init --template justinyoo/foundry-media-mcp-server
cd foundry-media-mcp-server
azd env set MAI_IMAGE_MODEL_NAME MAI-Image-2.7-Flash
azd up
```

Available `azd` environment variables:

| `azd` Environment Variable | Default | Description |
|---|---|---|
| `MAI_IMAGE_DEPLOYMENT` | `MAI-Image-2.7` | Image model deployment name |
| `MAI_IMAGE_MODEL_FORMAT` | `Microsoft` | Model catalog provider format |
| `MAI_IMAGE_MODEL_NAME` | `MAI-Image-2.7` | Catalog model name (for example, `MAI-Image-2.7-Flash` or `MAI-Image-2.6`) |
| `MAI_IMAGE_MODEL_VERSION` | `2026-11-02` | Catalog model version (for example, `2026-07-31` for `MAI-Image-2.6`) |
| `MAI_IMAGE_SKU_NAME` | `GlobalStandard` | Model deployment SKU name |
| `MAI_IMAGE_CAPACITY` | `1` | Model deployment capacity units |
| `DISABLE_LOCAL_AUTH` | `false` | Set to `true` to disable API key authentication and require Microsoft Entra ID |
| `AZURE_PRINCIPAL_TYPE` | `User` | Principal type for `AZURE_PRINCIPAL_ID` RBAC assignments (`User` or `ServicePrincipal`) |
| `DEPLOY_FAL_VIDEO` | `false` | Set to `true` to create a separate Foundry account with the fal video models |
| `AZURE_VIDEO_LOCATION` | `eastus2` | Region for the fal video account. Only `eastus2` is allowed because it offers all five models |

### Deploy fal Video Models

fal models are not available in most regions that support the image and speech models, so the template puts them in a separate Foundry account. Review the prerequisites in [Video API](#video-api) first: deploying these models accepts the [fal Terms of Service](https://fal.ai/legal) on behalf of your organization. The template does not register the preview feature.

```bash
az feature register --namespace Microsoft.CognitiveServices --name Fal.EnableDeploy
az feature show --namespace Microsoft.CognitiveServices --name Fal.EnableDeploy --query properties.state
```

After the state changes to `Registered`, turn on the option and provision:

```bash
azd env set DEPLOY_FAL_VIDEO true
azd up
```

Each model is deployed under its default name with capacity `2` (2 requests per minute). You pay for the videos you generate. Setting `DEPLOY_FAL_VIDEO` back to `false` does not delete resources that already exist.

### Connect Outputs to `.env`

Run `foundry-media init` from the initialized `foundry-media-mcp-server` directory. It reads the non-secret outputs of the current `azd` environment and offers them as defaults. See [Interactive Setup with `init`](#interactive-setup-with-init).

To copy the values yourself, list them with:

```bash
cd foundry-media-mcp-server
azd env get-values
```

- **For passwordless Microsoft Entra ID (`FOUNDRY_AUTH_MODE=entra`)**: Copy `AZURE_TENANT_ID`, `FOUNDRY_ENDPOINT`, `MAI_IMAGE_DEPLOYMENT`, `SPEECH_ENDPOINT`, and optionally `SPEECH_RESOURCE_ID` and `VIDEO_ENDPOINT` into `.env` (or enter them in `foundry-media init`). No API keys are needed, and you can provision with `azd env set DISABLE_LOCAL_AUTH true` before `azd up`. Ensure you are signed in with `azd auth login` or `az login`.
- **For API key authentication (`FOUNDRY_AUTH_MODE=apikey`, default)**: Copy `FOUNDRY_ENDPOINT`, `MAI_IMAGE_DEPLOYMENT`, `SPEECH_ENDPOINT`, and `SPEECH_REGION` into `.env` (or pass them to `foundry-media init`). Bicep outputs **never** emit `FOUNDRY_API_KEY`, so retrieve the key from the Azure portal or Azure CLI using `AZURE_RESOURCE_GROUP` and `AZURE_AI_ACCOUNT_NAME` from `azd env get-values` (leave `SPEECH_KEY` empty to reuse `FOUNDRY_API_KEY`). If you deployed the fal models, also copy `VIDEO_ENDPOINT` and set `VIDEO_KEY` to the key of the account in `AZURE_AI_VIDEO_ACCOUNT_NAME`:

```bash
az cognitiveservices account keys list --name <ai-account-name> --resource-group <resource-group>
```

Keep `.azure/` and `.env` local (both are listed in `.gitignore`).

### Preview, Access, and Cost Notice

- `MAI-Image-2.7` is a preview model with no SLA, and preview versions can retire over time; update `MAI_IMAGE_MODEL_NAME` and `MAI_IMAGE_MODEL_VERSION` when migrating.
- Standard Neural TTS, prebuilt voices, Fast Transcription, and Voice Live require no extra approval; Custom Neural Voice, Personal Voice (instant voice cloning), and Custom TTS Avatar require Microsoft [Limited Access](https://aka.ms/customneural) approval.
- The Foundry (`S0`) account incurs pay-as-you-go Azure charges when you call image, video, or speech APIs.

### Teardown

Delete the provisioned resource group and resources:

```bash
azd down
```

To reuse the same environment name immediately, run `azd down --purge` to permanently delete soft-deleted Cognitive Services accounts.

## `.env` File

At startup, the server reads a `.env` file once to fill in missing or empty settings; non-empty process environment variables always take precedence. It searches these locations in order and reads only the first file found:

1. The path in `FOUNDRY_MEDIA_ENV_FILE`
2. `~/.foundry-media/.env` (where `init` saves settings)
3. `.env` next to the executable
4. `src/FoundryMediaMcp/.env` (when building from source or running via `dotnet run`)

- If `FOUNDRY_MEDIA_ENV_FILE` points to a missing file, the server logs a warning to standard error and starts without `.env` values.
- `${VAR}` references inside values are used verbatim without expansion, except for a [home directory expression](#home-directory-expressions) at the start of `FOUNDRY_MEDIA_OUTPUT_DIR` or `FOUNDRY_MEDIA_INPUT_DIR`.

### Interactive Setup with `init`

Run `foundry-media init` in an interactive terminal (pipes and redirected input/output are not supported) to create or update `.env`. With the npm package, the command is `npx -y foundry-media init`, and with the NuGet package, it is `dnx foundry-media --prerelease --yes init`. See the [Quickstart](../README.md#quickstart) or [Copilot Setup](copilot-setup.md#building-and-publishing-from-source) for command examples. To configure `.env` manually, copy [`.env.example`](../src/FoundryMediaMcp/.env.example) to `~/.foundry-media/.env`.

- **Target file**: Creates or updates `~/.foundry-media/.env`. When `FOUNDRY_MEDIA_ENV_FILE` is set, saves to that absolute path even if the file does not exist yet; its parent directory must already exist.
- **Defaults from `azd`**: `init` runs `azd env get-values` in the current directory and offers these values as defaults: `AZURE_TENANT_ID`, `FOUNDRY_ENDPOINT`, `MAI_IMAGE_DEPLOYMENT`, `SPEECH_ENDPOINT`, `SPEECH_REGION`, `SPEECH_RESOURCE_ID`, and `VIDEO_ENDPOINT`. Values already saved in `.env` are kept; if any of them differ, `init` asks once whether to use the `azd` values instead. When `DISABLE_LOCAL_AUTH` is `true`, the default authentication mode is `entra`. API keys are never read from `azd`. If `azd` is not installed or the directory has no environment, `init` continues without these defaults.
- **Prompts and saving**: `init` first prompts for `FOUNDRY_AUTH_MODE` (`apikey` or `entra`; empty uses `apikey`) and then shows only the fields relevant to the selected mode (skipping API key and `SPEECH_REGION` prompts in `entra` mode). Each prompt shows the current or suggested value and `(Enter: keep, !clear: clear)`. Configure only the image, video, or speech settings you need. fal deployment names are not prompted for; add them to the file directly if yours differ from the defaults. Secret keys (existing and new) are never echoed, and process environment variables are not copied into the file. Changes are saved only if you enter `y` or `yes` at final confirmation (default: do not save; cancel with Escape, Ctrl+C, or EOF).
- **Folders**: `init` offers `~/foundry-media/output` for `FOUNDRY_MEDIA_OUTPUT_DIR` and `~/foundry-media/input` for `FOUNDRY_MEDIA_INPUT_DIR`. Both are saved as absolute paths, and folders that do not exist are created after you save. If a path is not valid, `init` asks again.
- **Syntax and validation**: Existing comments and other variables are preserved, while unsupported syntax (such as multiline values or `export`) fails without modifying the file. Values containing newlines, control characters, leading or trailing whitespace (trimmed on read), or content that cannot round-trip back to the same value are rejected and must be re-entered.

### Security and File Permissions

- **Atomic writes**: Saving writes to a temporary file in the same directory and atomically replaces `.env`; on Linux/macOS, both files are restricted to mode `600`.
- **Path safety**: Save paths containing symbolic links or junctions are rejected. Restrict write permissions on the configuration directory to trusted users to guard against concurrent path changes.
- **Plaintext keys**: `.env` is listed in `.gitignore` and stores API keys in plaintext when using `apikey` mode. Prefer `FOUNDRY_AUTH_MODE=entra` to avoid local static keys. Restrict file permissions, never share `.env` or commit keys to source code or shared configs, and verify how local credentials are protected.
- **Transport**: The server connects to Foundry and Speech over HTTPS; HTTP is permitted only for loopback addresses during local mock testing. Automatic HTTP redirects are disabled (`AllowAutoRedirect = false`). Video downloads follow up to 5 redirects and drop `Authorization`, `api-key`, and `Ocp-Apim-Subscription-Key` headers as soon as the target is on another origin.
- **Logging**: Default server logs and MCP error messages omit API keys, Bearer tokens, prompts, speech content, raw CLI credential output, and remote error bodies.
