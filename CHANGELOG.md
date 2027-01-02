# Changelog

## Unreleased

### Fixed

- Right after a release, `npx` could install the server without its executable, and the plugin could refer to a version that `npx` and `dnx` could not install yet. A release now waits until all packages can be installed. `npx` keeps an incomplete installation, so if it still reports that a package such as `@justinyoo/foundry-media-linux-x64` is missing, delete the `_npx` folder in the folder that `npm config get cache` prints.

## v1.0.0 (2027-01-02)

### Added

- Added an [Agent Plugin](docs/plugin.md), which adds the MCP server and both skills to GitHub Copilot CLI with `copilot plugin marketplace add justinyoo/foundry-media-mcp-server` and `copilot plugin install foundry-media@foundry-media`. It starts an installed server if the version is the same, and otherwise uses `dnx` or `npx`. If you already registered the server or installed the skills, see [Replace an Existing Installation](docs/plugin.md#replace-an-existing-installation).
- Added plugin files for Claude Code, Codex, Gemini CLI, and Cursor. Cursor has not been checked. See [Other Clients](docs/plugin.md#other-clients) for how to install the plugin and what was checked.
- Added a separate plugin for each skill, for people who register the server themselves: `foundry-media-generate@foundry-media` and `foundry-media-setup@foundry-media`. See [Agent Skills](docs/skills.md#one-skill-as-a-plugin).
- Added `foundry-media --version`, which prints the version and exits.

### Changed

- Errors about missing settings now tell you to run `init` and restart the server.

### Fixed

- Slow requests, such as image generation and transcription, no longer end early in GitHub Copilot CLI. If the server was registered without `--timeout`, Copilot CLI stopped waiting after 3 minutes, and the result was lost. The server now sends a progress notification every 10 seconds, so Copilot CLI keeps waiting up to the server's limit of 5 minutes.

### All Changes

- feat(plugin): package the server and skills as an agent plugin ([#25](https://github.com/justinyoo/foundry-media-mcp-server/pull/25))
- docs: update changelog for v1.0.0-preview.20261230-01 ([`f3ce619`](https://github.com/justinyoo/foundry-media-mcp-server/commit/f3ce619))
- chore: sync skill versions to 1.0.0-preview.20261230-01 ([`48b3e01`](https://github.com/justinyoo/foundry-media-mcp-server/commit/48b3e01))

[Compare the code](https://github.com/justinyoo/foundry-media-mcp-server/compare/v1.0.0-preview.20261230-01...v1.0.0)

## v1.0.0-preview.20261230-01 (2026-12-30)

### Added

- Added two optional Agent Skills. `foundry-media-generate` guides an AI agent through image, video, and speech tasks that need several tools, and asks for approval before billable video jobs. `foundry-media-setup` installs and registers the server after approval, and helps with settings, folders, access errors, and fal model deployments. See [Agent Skills](docs/skills.md).

### Fixed

- The server no longer needs `libicu` on Linux. Without it, the process ended on the first tool call, before it sent a request. File sizes in tool messages now have the same format on every computer, such as `1,234 bytes`, regardless of the regional settings.
- The server no longer ends on the first HTTPS request on Linux without OpenSSL (`libssl`), which images such as `node:24-bookworm-slim` do not include. Tools now return an error that names the packages to install. The documentation lists OpenSSL as a requirement for Linux.

### All Changes

- docs(skills): polish the skills and sync their version with releases ([#24](https://github.com/justinyoo/foundry-media-mcp-server/pull/24))
- feat(skills): add workflow skills for media tasks and setup ([#18](https://github.com/justinyoo/foundry-media-mcp-server/pull/18))
- docs: add README badges and GitHub Sponsors funding file ([#17](https://github.com/justinyoo/foundry-media-mcp-server/pull/17))
- docs: update changelog for v1.0.0-preview.20261229-01 ([`374dccc`](https://github.com/justinyoo/foundry-media-mcp-server/commit/374dccc))

[Compare the code](https://github.com/justinyoo/foundry-media-mcp-server/compare/v1.0.0-preview.20261229-01...v1.0.0-preview.20261230-01)

## v1.0.0-preview.20261229-01 (2026-12-29)

### Added

- Published the server to nuget.org and npmjs.com as `foundry-media`, so that `dnx foundry-media --prerelease --yes` and `npx -y foundry-media` run it without a separate installation. Both packages contain the Native AOT executable and read the same settings as the installed one.
- Added Windows ARM64, macOS x64, and Linux ARM64 to the release archives and install scripts. The new packages support the same six platforms.
- Registered the server in the MCP Registry as `io.github.justinyoo/foundry-media-mcp-server`.
- Added build provenance attestations for packages and release archives.

### Changed

- Releases wait for approval, publish to nuget.org and npmjs.com, and then create the GitHub release. If a registry fails, rerunning the failed jobs publishes only what is missing.
- Release notes list every commit since the previous release, including commits without a pull request, and each release adds its section to `CHANGELOG.md` on `main`.
- `scripts/install.ps1` installs the ARM64 executable instead of the x64 one on Windows ARM64.
- The Windows executable no longer contains the path of the build folder.

### All Changes

- feat: publish NuGet and npm packages for six platforms ([#16](https://github.com/justinyoo/foundry-media-mcp-server/pull/16))

[Compare the code](https://github.com/justinyoo/foundry-media-mcp-server/compare/v1.0.0-preview.20261228-01...v1.0.0-preview.20261229-01)

## v1.0.0-preview.20261228-01 (2026-12-28)

### Added

- Added `generate_video`, `get_video_status`, and `download_video` for fal video models on Microsoft Foundry (Kling v3 Pro, LTX 2.5 Fast and Pro, MiniMax H3 Max and Max Turbo), with API key and Microsoft Entra ID authentication. New settings: `VIDEO_ENDPOINT`, `VIDEO_KEY`, and `FAL_*_DEPLOYMENT`.
- Added the `DEPLOY_FAL_VIDEO` option (off by default) to the `azd` template, which creates a separate Microsoft Foundry account in `eastus2` with the fal video models.
- `init` offers the values of the current `azd` environment as defaults.

### Changed

- **Breaking:** Renamed the executable from `foundry-media-mcp` to `foundry-media`, the release archives to `foundry-media-<RID>`, and the install folder to `~/.foundry-media/bin`. Settings are saved to and read from `~/.foundry-media/.env` first.
- **Breaking:** Renamed `OUTPUT_DIR` to `FOUNDRY_MEDIA_OUTPUT_DIR`, `INPUT_ROOT` to `FOUNDRY_MEDIA_INPUT_DIR`, and `FOUNDRY_MEDIA_MCP_ENV_FILE` to `FOUNDRY_MEDIA_ENV_FILE`. The earlier names are ignored.
- **Breaking:** The output directory defaults to `~/foundry-media/output` instead of `~/foundry-media-mcp-output`. The input directory, which had no default, now defaults to `~/foundry-media/input`. `init` offers both and creates the folders.
- `FOUNDRY_MEDIA_OUTPUT_DIR` and `FOUNDRY_MEDIA_INPUT_DIR` accept paths that start with `~`, `$HOME`, `${HOME}`, `%USERPROFILE%`, or `$env:USERPROFILE`. `init` saves them as absolute paths.
- Tools that save files check that `FOUNDRY_MEDIA_OUTPUT_DIR` is writable before they send a billable request.

### Fixed

- `generate_image` no longer fails with HTTP 400 on Microsoft Foundry. JSON requests, including those from `generate_video`, are sent with a `Content-Length` header instead of chunked transfer encoding.

### All Changes

- fix(http): send Content-Length with JSON requests ([#15](https://github.com/justinyoo/foundry-media-mcp-server/pull/15))
- feat!: add fal video tools and rename the command to foundry-media ([#11](https://github.com/justinyoo/foundry-media-mcp-server/pull/11))
- feat(auth): support passwordless authentication with Microsoft Entra ID ([#10](https://github.com/justinyoo/foundry-media-mcp-server/pull/10))
- feat(infra): add azd and Bicep templates for Microsoft Foundry ([#9](https://github.com/justinyoo/foundry-media-mcp-server/pull/9))

[Compare the code](https://github.com/justinyoo/foundry-media-mcp-server/compare/v1.0.0-preview.20261215-01...v1.0.0-preview.20261228-01)

## v1.0.0-preview.20261215-01 (2026-12-15)

### Added

- Added the `foundry-media-mcp init` command to create or update `.env` in an interactive terminal without echoing keys. Preserves existing values and comments, asks for confirmation before saving, and restricts file permissions to 600 on Linux/macOS.

### Changed

- Translated project documentation, issue and PR templates, and `.env.example` into English, moved detailed documentation from `README.md` into `docs/`, and added Korean localizations under `localizations/ko/`.
- Publish `-preview` and `-preview.*` tags as the latest full release instead of prereleases. Other prerelease tags continue to be published as prereleases.
- Fixed the Korean spelling of "locale" ("로캘" to "로케일") in the README.

### All Changes

- docs: translate docs to English and reorganize reference guides ([#3](https://github.com/justinyoo/foundry-media-mcp-server/pull/3))
- feat: add interactive init command ([#2](https://github.com/justinyoo/foundry-media-mcp-server/pull/2))
- docs: update changelog for first preview release ([`77de2cc`](https://github.com/justinyoo/foundry-media-mcp-server/commit/77de2cc))
- docs: use standard Korean term for locale ([`3e40bd6`](https://github.com/justinyoo/foundry-media-mcp-server/commit/3e40bd6))
- ci: publish preview tags as latest releases ([`7fa89d6`](https://github.com/justinyoo/foundry-media-mcp-server/commit/7fa89d6))

[Compare the code](https://github.com/justinyoo/foundry-media-mcp-server/compare/v1.0.0-preview.20261130-01...v1.0.0-preview.20261215-01)

## v1.0.0-preview.20261130-01 (2026-11-30)

### Added

- Stdio MCP server providing Microsoft Foundry image generation/editing and Azure Speech tools
- .NET solution, local mock-server test suite, and Native AOT publishing configuration
- Environment variable configuration via `.env` files
- CI workflow that builds Native AOT executables for Windows, Linux, and macOS and publishes them to GitHub Releases
- PowerShell and Bash scripts to install the latest release into the user's home directory
