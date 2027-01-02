# Tools and Behavior

## Tools

| Tool | Input and Output |
|---|---|
| `generate_image` | Generates a PNG from a prompt. Default size is 1024×1024, with a minimum of 768 on each side. `transparentBackground` requires support from the deployed model. |
| `edit_image` | Takes 1–5 PNG or JPEG files and edit instructions, and saves the resulting PNG. |
| `generate_video` | Starts a text-to-video job, or an image-to-video job when `imagePath` is set, and returns a job ID. `prompt` and `model` are required. |
| `get_video_status` | Takes a job ID and returns `IN_QUEUE`, `IN_PROGRESS`, `COMPLETED`, or `FAILED` with a reason. |
| `download_video` | Takes the job ID of a completed job and saves the MP4. |
| `text_to_speech` | Synthesizes text to an audio file. Default voice is `ko-KR-SunHiNeural` and default format is `Mp3`. `Wav` output is also supported, along with optional speaking style and rate. |
| `list_voices` | Lists available voices in the region by locale. Default locale is `ko-KR`. |
| `speech_to_text` | Sends a local audio file to the Fast Transcription API and returns the transcribed text. Default locale is `ko-KR`. |

Generating an image or speech, or downloading a video, returns the absolute path of the saved file. For images, explicitly setting `includePreview` to `true` also returns the image inline. When a file name collides with an existing file, a numeric suffix is appended instead of overwriting the existing file.

### Video Generation

Generation usually takes 1–5 minutes, so it is split into three calls: start a job with `generate_video`, check it with `get_video_status`, and save the result with `download_video`. The job ID (for example, `kling-v3-pro:<request-id>`) contains everything needed to find the job, so it still works after the server restarts. It works only with the Foundry resource that created it.

| `model` | `durationSeconds` (default) | `resolution` | `aspectRatio` |
|---|---|---|---|
| `KlingV3Pro` | 3–15 (5) | Not available | `16:9`, `9:16`, `1:1` |
| `Ltx25Fast` | Even numbers 6–20, up to 10 at `1440p` and `2160p` (6) | `720p`, `1080p`, `1440p`, `2160p` | `16:9`, `9:16` |
| `Ltx25Pro` | 6, 8, 10 (6) | `720p`, `1080p` | `16:9`, `9:16` |
| `MiniMaxH3Max`, `MiniMaxH3MaxTurbo` | 1–15 (5) | `480P`, `768P`, `1080P` | `21:9`, `16:9`, `4:3`, `1:1`, `3:4`, `9:16` |

- When `resolution` or `aspectRatio` is omitted, the service uses the model's default. Price depends on the model, length, and resolution.
- `imagePath` accepts a PNG or JPEG file of up to 10 MB and uses it as the first frame. With an image, only the LTX models accept `aspectRatio` (including `auto`); the other models follow the shape of the image.
- Videos include sound unless `generateAudio` is `false`. The MiniMax models always add sound, so they reject `false`.
- `generate_video` checks that `FOUNDRY_MEDIA_OUTPUT_DIR` is writable before it starts the job, so a wrong folder does not cost anything.
- Every `generate_video` call starts a new billable job, even if the video is never downloaded. If the call fails with a timeout or network error, the job may still have started.
- Download finished videos soon, because the service may delete them later.
- Sora, reference-to-video, end frames, multi-shot prompts, and job cancellation are not supported.

### Audio

Transcription accepts `.wav`, `.mp3`, `.ogg`, `.opus`, `.spx`, `.flac`, `.wma`, `.aac`, `.amr`, and `.webm` extensions. File size must be under 500,000,000 bytes. The service's under-5-hour duration limit and actual codec support are not checked locally and may result in a service error.

Text-to-speech output is capped at 10 minutes by the service.

## File and Error Handling

- Input files must reside within `FOUNDRY_MEDIA_INPUT_DIR` (`~/foundry-media/input` by default) or `FOUNDRY_MEDIA_OUTPUT_DIR` (`~/foundry-media/output` by default).
- Paths are normalized, and the resolved targets of symbolic links and Windows junctions are verified to remain inside the allowed directories.
- This check is not a sandbox that replaces OS permissions. Because a race condition remains where another process could swap a file or link between path validation and file open, grant write access on allowed directories only to trusted users.
- Only HTTP 429 responses are retried, up to 3 total attempts. `Retry-After` delays are clamped to 0–60 seconds and respect cancellation. Network errors with uncertain outcomes and HTTP 401/403 responses are not automatically retried to avoid duplicate generation and billing (on HTTP 401 in `entra` mode, the cached token for that OAuth scope is invalidated so the next call requests a fresh token).
- The server stops requests that take longer than 5 minutes. Until then, it sends a progress notification every 10 seconds to clients that request progress updates, so that they keep waiting. See [Client Requirements and Timeouts](copilot-setup.md#client-requirements-and-timeouts).
- If a setting is missing, the error message names it and tells you to run `init` and restart the server.
- Automatic HTTP redirects are disabled. Only `download_video` follows redirects, up to 5. Credential headers (`Authorization`, `api-key`, `Ocp-Apim-Subscription-Key`) are never sent to a different host, including when the service returns a download URL on another host.
- Videos are streamed to disk and checked for an MP4 header. A failed, invalid, or cancelled download leaves no file behind.
- In `entra` mode, MAI Image, fal video, and Azure Speech REST calls request Microsoft Entra ID tokens scoped to `https://cognitiveservices.azure.com/.default`. Service and authentication errors return sanitized troubleshooting guidance without exposing Bearer tokens, API keys, raw CLI output, or remote error bodies.

## Verification Status

CI runs mock MCP integration tests, including both API key and Microsoft Entra ID modes, against Native AOT executables on Windows, macOS, and Linux, on x64 and ARM64. It repeats them with the server installed from the NuGet package, the npm package, and the install scripts. On the same platforms, CI also installs the [plugin](plugin.md) in GitHub Copilot CLI, Claude Code, Codex, and Gemini CLI, both from a local copy and from GitHub, and checks that each client starts the server and finds the skills. These checks do not use a real model.

The fal REST API was checked against live deployments in `eastus2` on 2026-12-27 with MiniMax H3 Max Turbo, LTX 2.5 Fast, and Kling v3 Pro. Creating a job, checking its status, reading the result, and downloading the MP4 all worked with both an API key (`api-key` header) and Microsoft Entra ID. On 2026-12-28, the video tools themselves were run in `entra` mode against resources created by the `azd` template: text-to-video with MiniMax H3 Max Turbo and image-to-video with Kling v3 Pro. LTX 2.5 Pro and MiniMax H3 Max were not called. The Microsoft documentation shows only Microsoft Entra ID examples for these preview models, so API key support may change.

`edit_image` was also run in `entra` mode with `MAI-Image-2.7` on 2026-12-28.

On 2027-01-02, all eight tools were run in `apikey` mode on macOS ARM64, by a real model in GitHub Copilot CLI with the [plugin](plugin.md). This covered listing voices, synthesizing speech, transcribing it again, generating and editing an image with `MAI-Image-2.7`, and text-to-video with MiniMax H3 Max Turbo. The Speech tools used `FOUNDRY_API_KEY`, because their endpoint belongs to the same resource.

Other real Azure integration has not yet been verified. In particular, transparent background support, `generate_image` in `entra` mode, and live Microsoft Entra ID authentication for Speech (including whether Speech TTS REST on custom subdomains accepts plain `Authorization: Bearer <token>` or requires `SPEECH_RESOURCE_ID` for `aad#<resourceId>#<token>`) should be confirmed against live resources.

### References

- [MAI Image Models](https://learn.microsoft.com/azure/foundry/foundry-models/how-to/use-foundry-models-mai-image)
- [Fal models on Microsoft Foundry](https://learn.microsoft.com/azure/foundry/how-to/fal-ai-models/enable-fal-models)
- [Speech TTS REST API](https://learn.microsoft.com/azure/ai-services/speech-service/rest-text-to-speech)
- [Fast Transcription API](https://learn.microsoft.com/azure/ai-services/speech-service/fast-transcription-create)
- [Authenticate requests to Foundry Tools with Microsoft Entra ID](https://learn.microsoft.com/azure/ai-services/authentication#authenticate-with-microsoft-entra-id)
- [Role-based access control for Speech resources](https://learn.microsoft.com/azure/ai-services/speech-service/role-based-access-control)
