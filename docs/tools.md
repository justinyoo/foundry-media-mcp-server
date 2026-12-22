# Tools and Behavior

## Tools

| Tool | Input and Output |
|---|---|
| `generate_image` | Generates a PNG from a prompt. Default size is 1024×1024, with a minimum of 768 on each side. `transparentBackground` requires support from the deployed model. |
| `edit_image` | Takes 1–5 PNG or JPEG files and edit instructions, and saves the resulting PNG. |
| `text_to_speech` | Synthesizes text to an audio file. Default voice is `ko-KR-SunHiNeural` and default format is `Mp3`. `Wav` output is also supported, along with optional speaking style and rate. |
| `list_voices` | Lists available voices in the region by locale. Default locale is `ko-KR`. |
| `speech_to_text` | Sends a local audio file to the Fast Transcription API and returns the transcribed text. Default locale is `ko-KR`. |

Generating an image or speech returns the absolute path of the saved file. For images, explicitly setting `includePreview` to `true` also returns the image inline. When a file name collides with an existing file, a numeric suffix is appended instead of overwriting the existing file.

Transcription accepts `.wav`, `.mp3`, `.ogg`, `.opus`, `.spx`, `.flac`, `.wma`, `.aac`, `.amr`, and `.webm` extensions. File size must be under 500,000,000 bytes. The service's under-5-hour duration limit and actual codec support are not checked locally and may result in a service error.

Text-to-speech output is capped at 10 minutes by the service.

## File and Error Handling

- Input files must reside within `OUTPUT_DIR` or an explicitly configured `INPUT_ROOT`. If `INPUT_ROOT` is not set, only the output directory is allowed.
- Paths are normalized, and the resolved targets of symbolic links and Windows junctions are verified to remain inside the allowed directories.
- This check is not a sandbox that replaces OS permissions. Because a race condition remains where another process could swap a file or link between path validation and file open, grant write access on allowed directories only to trusted users.
- Only HTTP 429 responses are retried, up to 3 total attempts. `Retry-After` delays are clamped to 0–60 seconds and respect cancellation. Network errors with uncertain outcomes and HTTP 401/403 responses are not automatically retried to avoid duplicate generation and billing (on HTTP 401 in `entra` mode, the cached token for that OAuth scope is invalidated so the next call requests a fresh token).
- Automatic HTTP redirects are disabled by default, and credential headers (`Authorization`, `api-key`, `Ocp-Apim-Subscription-Key`) are never forwarded across different hosts.
- In `entra` mode, MAI Image and Azure Speech REST calls request Microsoft Entra ID tokens scoped to `https://cognitiveservices.azure.com/.default`. Service and authentication errors return sanitized troubleshooting guidance without exposing Bearer tokens, API keys, raw CLI output, or remote error bodies.

## Verification Status

Mock MCP integration tests (including both API key and Microsoft Entra ID modes) have been run against published Native AOT executables on Windows x64, and CI builds and tests on Windows x64, Linux x64, and macOS ARM64. macOS ARM64 Native AOT binaries are published and tested in CI release workflows.

Real Azure integration has not yet been verified. In particular, image request payload format, transparent background support, multipart fields, voice listing, reusing a Foundry key for Speech, and live Microsoft Entra ID authentication (including whether Speech TTS REST on custom subdomains accepts plain `Authorization: Bearer <token>` or requires `SPEECH_RESOURCE_ID` for `aad#<resourceId>#<token>`) should be confirmed against live resources.

### References

- [MAI Image Models](https://learn.microsoft.com/azure/foundry/foundry-models/how-to/use-foundry-models-mai-image)
- [Speech TTS REST API](https://learn.microsoft.com/azure/ai-services/speech-service/rest-text-to-speech)
- [Fast Transcription API](https://learn.microsoft.com/azure/ai-services/speech-service/fast-transcription-create)
- [Authenticate requests to Foundry Tools with Microsoft Entra ID](https://learn.microsoft.com/azure/ai-services/authentication#authenticate-with-microsoft-entra-id)
- [Role-based access control for Speech resources](https://learn.microsoft.com/azure/ai-services/speech-service/role-based-access-control)
