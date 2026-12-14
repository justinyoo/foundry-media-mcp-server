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
