# Configuration

## Environment Variables

### Image API

| Variable | Description |
|---|---|
| `FOUNDRY_ENDPOINT` | Image API endpoint. Example: `https://<resource>.services.ai.azure.com` |
| `FOUNDRY_API_KEY` | Image API key. Also used for Speech APIs when `SPEECH_KEY` is not set |
| `MAI_IMAGE_DEPLOYMENT` | Image model deployment name. Defaults to `MAI-Image-2.7` |

### Speech API

| Variable | Description |
|---|---|
| `SPEECH_ENDPOINT` | Speech resource endpoint. Example: `https://<resource>.cognitiveservices.azure.com` |
| `SPEECH_REGION` | Azure region used when `SPEECH_ENDPOINT` is not set. Example: `koreacentral` |
| `SPEECH_KEY` | Speech API key. Falls back to `FOUNDRY_API_KEY` if omitted |

### File Paths and Configuration

| Variable | Description |
|---|---|
| `OUTPUT_DIR` | Absolute path to the output directory. Defaults to `foundry-media-mcp-output` under the user's home directory |
| `INPUT_ROOT` | Optional absolute path to an additional allowed directory for input files |
| `FOUNDRY_MEDIA_MCP_ENV_FILE` | Optional absolute path to the `.env` file to read. When set, default locations are not searched |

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

### Connect Outputs to `.env`

Read non-secret outputs from the initialized `foundry-media-mcp-server` directory:

```bash
cd foundry-media-mcp-server
azd env get-values
```

Copy `FOUNDRY_ENDPOINT`, `MAI_IMAGE_DEPLOYMENT`, `SPEECH_ENDPOINT`, and `SPEECH_REGION` into `.env` (or pass them to `foundry-media-mcp init`).

Bicep outputs **never** emit `FOUNDRY_API_KEY`. For API key authentication, retrieve the key from the Azure portal or Azure CLI using `AZURE_RESOURCE_GROUP` and `AZURE_AI_ACCOUNT_NAME` from `azd env get-values` (leave `SPEECH_KEY` empty to reuse `FOUNDRY_API_KEY`):

```bash
az cognitiveservices account keys list --name <ai-account-name> --resource-group <resource-group>
```

Keep `.azure/` and `.env` local (both are listed in `.gitignore`).

### Preview, Access, and Cost Notice

- `MAI-Image-2.7` is a preview model with no SLA, and preview versions can retire over time; update `MAI_IMAGE_MODEL_NAME` and `MAI_IMAGE_MODEL_VERSION` when migrating.
- Standard Neural TTS, prebuilt voices, Fast Transcription, and Voice Live require no extra approval; Custom Neural Voice, Personal Voice (instant voice cloning), and Custom TTS Avatar require Microsoft [Limited Access](https://aka.ms/customneural) approval.
- The Foundry (`S0`) account incurs pay-as-you-go Azure charges when you call image or speech APIs.

### Teardown

Delete the provisioned resource group and resources:

```bash
azd down
```

To reuse the same environment name immediately, run `azd down --purge` to permanently delete soft-deleted Cognitive Services accounts.

## `.env` File

At startup, the server reads a `.env` file once to fill in missing or empty settings; non-empty process environment variables always take precedence. It searches these locations in order and reads only the first file found:

1. The path in `FOUNDRY_MEDIA_MCP_ENV_FILE`
2. `.env` next to the executable (used by published executables)
3. `src/FoundryMediaMcp/.env` (when building from source or running via `dotnet run`)

- If `FOUNDRY_MEDIA_MCP_ENV_FILE` points to a missing file, the server logs a warning to standard error and starts without `.env` values.
- `${VAR}` references inside values are used verbatim without expansion.

### Interactive Setup with `init`

Run `foundry-media-mcp init` in an interactive terminal (pipes and redirected input/output are not supported) to create or update `.env`. See the [Quickstart](../README.md#quickstart) or [Copilot Setup](copilot-setup.md#building-and-publishing-from-source) for command examples. To configure `.env` manually, copy [`.env.example`](../src/FoundryMediaMcp/.env.example) to the project directory or published executable directory.

- **Target file**: Updates the first existing file in the search order above. If none exists, creates `.env` in the executable directory (published binaries) or project directory (source builds and `dotnet run`). When `FOUNDRY_MEDIA_MCP_ENV_FILE` is set, saves to that absolute path even if the file does not exist yet; its parent directory must already exist.
- **Prompts and saving**: Each prompt shows `(Enter: keep, !clear: clear)`. Configure only the image or speech settings you need. Secret keys (existing and new) are never echoed, and process environment variables are not copied into the file. Changes are saved only if you enter `y` or `yes` at final confirmation (default: do not save; cancel with Escape, Ctrl+C, or EOF).
- **Syntax and validation**: Existing comments and other variables are preserved, while unsupported syntax (such as multiline values or `export`) fails without modifying the file. Values containing newlines, control characters, leading or trailing whitespace (trimmed on read), or content that cannot round-trip back to the same value are rejected and must be re-entered.

### Security and File Permissions

- **Atomic writes**: Saving writes to a temporary file in the same directory and atomically replaces `.env`; on Linux/macOS, both files are restricted to mode `600`.
- **Path safety**: Save paths containing symbolic links or junctions are rejected. Restrict write permissions on the configuration directory to trusted users to guard against concurrent path changes.
- **Plaintext keys**: `.env` is listed in `.gitignore` and stores keys in plaintext. Restrict file permissions, never share it or commit keys to source code or shared configs, and verify how local credentials are protected.
- **Transport**: The server connects to Foundry and Speech over HTTPS; HTTP is permitted only for loopback addresses during local mock testing.
- **Logging**: Default server logs omit keys, prompts, speech content, and remote error bodies.
