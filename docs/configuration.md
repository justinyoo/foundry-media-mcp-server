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
| `INPUT_ROOT` | Optional absolute path to an additional directory from which input files can be read |
| `FOUNDRY_MEDIA_MCP_ENV_FILE` | Optional absolute path to the `.env` file to read. When set, default locations are not searched |

## Provisioning Azure Resources with `azd`

This repository includes `azure.yaml` and modular Bicep templates under `infra/` so you can provision the required Azure resources with [Azure Developer CLI (`azd`)](https://learn.microsoft.com/azure/developer/azure-developer-cli/). Because the MCP server runs locally over `stdio`, `azd up` (or `azd provision`) provisions infrastructure only and does not deploy an Azure hosting service.

### Prerequisites

- A **paid Azure subscription** (MAI image models have `0` RPM quota on Free Tier 0)
- **Owner** or **User Access Administrator** permissions on the target subscription or resource group so Bicep can create data-plane RBAC role assignments
- [Azure Developer CLI (`azd`)](https://learn.microsoft.com/azure/developer/azure-developer-cli/install-azd) and [Azure CLI (`az`)](https://learn.microsoft.com/cli/azure/install-azure-cli)

### Provisioned Resources

Running `azd up` creates the following resources inside `rg-<environmentName>` in `AZURE_LOCATION`:

- **Microsoft Foundry account** (`Microsoft.CognitiveServices/accounts`, `kind: 'AIServices'`, `S0`, `allowProjectManagement: true`, custom subdomain, System-assigned Managed Identity) — provides both MAI Image and Azure Speech APIs
- **Default Microsoft Foundry project** (`Microsoft.CognitiveServices/accounts/projects`, System-assigned Managed Identity) with the **Foundry User** role on the Foundry account
- **Image model deployment** (`Microsoft.CognitiveServices/accounts/deployments`): `MAI-Image-2.7` (`format: 'Microsoft'`, `version: '2026-11-02'`, `GlobalStandard`, capacity `1`)
- **Data-plane RBAC assignments** for `AZURE_PRINCIPAL_ID`: **Foundry User** (`53ca6127-db72-4b80-b1b0-d745d6d5456d`), **Cognitive Services User** (`a97b65f3-24c7-4388-baec-2e87135dc908`), and **Cognitive Services Speech User** (`f2dc8367-1007-4938-bd23-fe263f013447`)

### Supported Regions

`AZURE_LOCATION` is restricted to regions that support `MAI-Image-2.7`, Neural TTS, and Fast Transcription together: `eastus`, `swedencentral`, `westeurope`, and `westus`. Confirm model availability in your subscription with `az cognitiveservices model list --location <region>`.

### Provision and Customize Parameters

Initialize the template and provision with default settings in one step:

```bash
azd auth login
azd init --template justinyoo/foundry-media-mcp-server --up
```

To override defaults before provisioning, initialize without `--up`, set variables with `azd env set`, and then run `azd up`:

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

Inspect non-secret outputs from the initialized `foundry-media-mcp-server` directory after provisioning:

```bash
cd foundry-media-mcp-server
azd env get-values
```

Copy `FOUNDRY_ENDPOINT`, `MAI_IMAGE_DEPLOYMENT`, `SPEECH_ENDPOINT`, and `SPEECH_REGION` into `.env` (or pass them into `foundry-media-mcp init`).

For security, Bicep outputs **never** emit `FOUNDRY_API_KEY`. When using API key authentication, retrieve the key from the Azure portal or with Azure CLI (using `AZURE_RESOURCE_GROUP` and `AZURE_AI_ACCOUNT_NAME` from `azd env get-values`). Leave `SPEECH_KEY` empty to reuse `FOUNDRY_API_KEY`:

```bash
az cognitiveservices account keys list --name <ai-account-name> --resource-group <resource-group>
```

Keep `.azure/` and `.env` local and never commit them (both are listed in `.gitignore`).

### Preview, Access, and Cost Notice

- `MAI-Image-2.7` is a preview model without an SLA, and preview model versions can retire over time. Update `MAI_IMAGE_MODEL_NAME` and `MAI_IMAGE_MODEL_VERSION` when migrating to a newer version.
- Standard Neural TTS, prebuilt voices, Fast Transcription, and Voice Live work without additional approval; Custom Neural Voice, Personal Voice (instant voice cloning), and Custom TTS Avatar require Microsoft [Limited Access](https://aka.ms/customneural) approval.
- The provisioned Foundry (`S0`) account incurs pay-as-you-go Azure charges when you invoke image or speech APIs.

### Teardown

Remove the provisioned resource group and resources when you are done:

```bash
azd down
```

If you plan to recreate resources with the same environment name immediately, pass `--purge` (`azd down --purge`) so soft-deleted Cognitive Services accounts are permanently removed.

## `.env` File

At startup, the server reads a `.env` file once and fills in any settings that are missing or empty in the process environment. Non-empty process environment variables take precedence over values in `.env`. The server searches the following locations in order and reads only the first file found:

1. The file specified in `FOUNDRY_MEDIA_MCP_ENV_FILE`
2. `.env` in the same directory as the executable. Published executables use this location.
3. `src/FoundryMediaMcp/.env` when building from source or running via `dotnet run`

If the file specified in `FOUNDRY_MEDIA_MCP_ENV_FILE` does not exist, the server writes a warning to standard error and starts without `.env` values. `${VAR}` references inside values are used verbatim without expansion.

### Interactive Setup with `init`

Run `foundry-media-mcp init` to enter settings in a terminal and create or update `.env`. See the [Quickstart](../README.md#quickstart) or [Copilot Setup](copilot-setup.md#building-and-publishing-from-source) for command examples. To configure it manually, copy [`.env.example`](../src/FoundryMediaMcp/.env.example) to `.env` in the project directory or the published executable directory and fill in the required values.

`init` updates the first existing file found using the search order above. If no file exists, it creates one in the executable directory for published binaries, or in the project directory for source builds and `dotnet run`. When `FOUNDRY_MEDIA_MCP_ENV_FILE` is set, `init` saves to that absolute path even if the file does not exist yet; its parent directory must already exist.

Each prompt displays `(Enter: keep, !clear: clear)`. Press Enter to keep the existing value or type `!clear` to clear it. You can configure only the image or speech settings you need. Secret keys are never echoed on screen (neither existing values nor new input), and process environment variables are not copied into the file. Changes are written only when you enter `y` or `yes` at the final confirmation prompt. The default is not to save, and you can cancel with Escape, Ctrl+C, or EOF.

`init` requires an interactive terminal and does not support pipes or redirected input/output. Existing comments and other variables are preserved, while unsupported syntax such as multiline values or `export` causes an error without modifying the file. New values that contain newlines or control characters, or that cannot be round-tripped back to the same value by the server, must be re-entered. Because the server trims values when reading them, values with leading or trailing whitespace are also rejected.

### Security and File Permissions

Saving writes to a temporary file in the same directory and atomically replaces the target file; on Linux/macOS, both the temporary file and the final file are restricted to mode 600. Save paths containing symbolic links or junctions are rejected. Because another process could concurrently modify the path, also restrict write permissions on the configuration directory to trusted users.

`.env` is listed in `.gitignore`. Because keys are stored in plaintext, restrict file permissions and do not share the file.

The server uses HTTPS when connecting to Foundry and Speech services. HTTP is permitted only for loopback addresses during local mock testing.

Do not place keys in source code or shared configuration files, and verify how local credentials are stored and protected. Default server logs do not record keys, prompts, speech content, or remote error bodies.
