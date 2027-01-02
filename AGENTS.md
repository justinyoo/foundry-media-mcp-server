# AGENTS.md

Guidelines for coding agents working in this repository. See [README.md](README.md) for usage instructions and configuration examples.

Always use `/` as the path separator in documentation and commands regardless of operating system.

## 1. Project Overview

A .NET 11 stdio MCP server that exposes Microsoft Foundry image, video, and speech APIs as MCP tools.

| Path | Role |
| --- | --- |
| `src/FoundryMediaMcp/Program.cs` | Host setup, logging, and MCP tool registration |
| `src/FoundryMediaMcp/ImageTools.cs` | `generate_image` and `edit_image` tools |
| `src/FoundryMediaMcp/VideoTools.cs` | `generate_video`, `get_video_status`, and `download_video` tools |
| `src/FoundryMediaMcp/VideoModelSpec.cs` | fal video model routes, deployment names, limits, and job ID format |
| `src/FoundryMediaMcp/SpeechTools.cs` | `text_to_speech`, `list_voices`, and `speech_to_text` tools |
| `src/FoundryMediaMcp/FoundrySettings.cs` | Environment variable loading and validation |
| `src/FoundryMediaMcp/InitCommand.cs` | Interactive `init` command that writes `~/.foundry-media/.env` |
| `src/FoundryMediaMcp/AzdEnvironment.cs` | `azd` environment values used as `init` defaults |
| `src/FoundryMediaMcp/EntraTokenProvider.cs` | Per-scope Microsoft Entra ID token provider and request authentication models |
| `src/FoundryMediaMcp/ApiHttp.cs` | HTTP requests, authentication headers, retries, and error handling |
| `src/FoundryMediaMcp/ProgressHeartbeat.cs` | Progress notifications that keep clients waiting during slow tool calls |
| `src/FoundryMediaMcp/FileStore.cs` | Input path restrictions and output file saving |
| `src/FoundryMediaMcp/JsonModels.cs` | JSON models and source-generation context (`ToolJsonContext`) |
| `src/FoundryMediaMcp/README.md`, `src/FoundryMediaMcp/.mcp/server.json` | README for nuget.org, and MCP server manifest for the NuGet package and the MCP Registry |
| `npm/foundry-media/` | npm package: launcher, platform list, and README for npmjs.com |
| `npm/scripts/`, `npm/tests/` | npm packaging and publishing scripts, and their tests |
| `scripts/` | Install scripts that download the latest GitHub release |
| `plugin.json`, `mcp.json`, `marketplace.json` | Agent Plugin with the MCP server and the skills, and the marketplace that offers it |
| `.claude-plugin/`, `.agents/plugins/`, `.cursor-plugin/`, `gemini-extension.json` | Plugin and marketplace files for Claude Code, Codex, Cursor, and Gemini CLI |
| `scripts/start-server`, `scripts/start-server.cmd` | Scripts that start the server for the plugin with an installed executable, `dnx`, or `npx` |
| `skills/` | Optional Agent Skills: `SKILL.md`, README, evaluation, plugin manifest, and thumbnail for each skill |
| `tests/FoundryMediaMcp.Tests/` | xUnit v3 tests, local mock server, and MCP test client |
| `tests/packaging/` | Checks for the contents and installation of the NuGet and npm packages, and for the plugin in GitHub Copilot CLI, Claude Code, Codex, and Gemini CLI, from a local copy and from GitHub |
| `tests/plugin/`, `.github/tools/copilot/`, `.github/tools/other-clients/` | Tests for the plugin files and the start scripts, and the pinned versions of the clients that CI uses to install the plugin |
| `tests/skills/`, `.github/tools/vally/` | Tests for the skills, and the pinned version of Vally that checks their format |
| `.github/workflows/` | `_build-and-verify.yml` and `_check-plugin.yml` (shared), `ci.yml` (pull requests and `main`), and `release.yml` (tags) |
| `.github/scripts/`, `tests/scripts/` | Scripts that write the release notes, wait until the published packages can be installed, and then update `CHANGELOG.md` and the version of the skills and the plugin, and the tests for these scripts |
| `Directory.Build.props` | Shared MSBuild properties |
| `Directory.Packages.props` | Central package version management |
| `global.json` | .NET SDK version and test runner (Microsoft.Testing.Platform) configuration |
| `FoundryMediaMcp.slnx` | Solution containing the server and test projects |

## 2. Development Environment and Configuration Files

- Follow the SDK version in `global.json`. Do not change it arbitrarily.
- Keep shared properties (`TargetFramework`, `Nullable`, `ImplicitUsings`, etc.) in `Directory.Build.props`. Put only project-specific properties in individual `.csproj` files.
- Manage package versions exclusively in `Directory.Packages.props`. Do not specify `Version` on `PackageReference` items in `.csproj` files.
- Float package versions by major version (for example, `11.*`, `4.*`). Rebuild and run the full test suite whenever bumping a major version.
- When adding a new project, also register it in `FoundryMediaMcp.slnx`.
- Keep the supported platforms the same in `FoundryMediaMcp.csproj` (`ToolPackageRuntimeIdentifiers`), `npm/foundry-media/platforms.json`, the workflows, and the install scripts.
- Trusted publishing on nuget.org and npmjs.com depends on the workflow file name `release.yml` and the environment name `release`. Discuss with the user before renaming them.
- The MCP Registry identifies the server by `name` in `.mcp/server.json`. Keep `mcpName` in `npm/foundry-media/package.json` and the `mcp-name` comment in `src/FoundryMediaMcp/README.md` the same.

## 3. Building and Testing

Run from the repository root:

```bash
dotnet build FoundryMediaMcp.slnx
dotnet test --solution FoundryMediaMcp.slnx
```

- The test runner is Microsoft.Testing.Platform. Run an individual test project with `dotnet test --project tests/FoundryMediaMcp.Tests/FoundryMediaMcp.Tests.csproj`.
- Tests use only a local mock server. Never pass real Azure credentials to test processes.
- Real Foundry or Speech API calls incur charges; do not invoke them without explicit user approval.
- Pass `TestContext.Current.CancellationToken` to async APIs in tests (`xUnit1051`).
- When changing files under `npm/` or `.github/scripts/`, run `node --test "npm/tests/*.test.mjs" "tests/scripts/*.test.mjs"`. See `CONTRIBUTING.md` for creating and testing the packages locally.
- When changing the plugin files or `scripts/start-server*`, run `node --test "tests/plugin/*.test.mjs"`. To try the plugin in GitHub Copilot CLI, set `COPILOT_HOME` and `COPILOT_CACHE_HOME` to temporary folders, because the plugin takes precedence over a `foundry-media` server that the user registered.
- When changing files under `skills/`, or tools, settings, or error messages that a skill mentions, run `node --test "tests/skills/*.test.mjs"` and the Vally checks in `CONTRIBUTING.md`. Do not run the evaluations without explicit user approval, because they use an AI model.
- Never publish to nuget.org, npmjs.com, or the MCP Registry, and never push a tag, without explicit user approval. Pushing a tag starts a release.
- When adding new behavior or fixing a bug, add tests that verify the behavior.

## 4. MCP and Native AOT Constraints

- Because the server uses stdio transport, standard output is reserved exclusively for the MCP protocol. Never write to standard output with `Console.WriteLine` or similar; send logs to standard error. This also applies to the npm launcher and `scripts/start-server*`. Only commands that exit without starting the server, such as `init` and `--version`, may write to it.
- Native AOT publishing must remain supported. Do not introduce reflection-based JSON serialization, dynamic code generation, or runtime assembly loading.
- Register new JSON models in `ToolJsonContext` in `JsonModels.cs`.
- Do not suppress trimming or AOT warnings (`IL2xxx`, `IL3xxx`); fix the underlying cause.
- When adding or modifying tools, keep the `McpServerTool` attribute's name and `ReadOnly`, `Destructive`, and `OpenWorld` hints aligned with actual behavior, and update the tool list in `README.md`, `docs/tools.md`, `localizations/ko/`, and the skills that use the tool.
- In `mcp.json`, use only the fields that Agent Plugins 1.0.0 defines, because clients skip a server that has other fields, such as `timeout`. Do not set `FOUNDRY_MEDIA_ENV_FILE` there, because `init` saves to the default location.
- When changing the server in `mcp.json` or the description in `plugin.json`, make the same change in `.claude-plugin/` and `gemini-extension.json`, because Claude Code and Gemini CLI do not read the two files in the repository root.
- Keep the order of methods the same in `scripts/start-server`, `scripts/start-server.cmd`, and `docs/plugin.md`.
- For changes that affect AOT, also test against the executable published for the target runtime. See `docs/copilot-setup.md` and `CONTRIBUTING.md` for publish commands.

## 5. Security and File Handling

- Never commit secrets such as API keys, real endpoint values, or `.env` files. Use placeholders like `<local-secret>` in documentation and examples.
- Do not expose API keys or remote server error bodies in error messages or logs.
- Restrict input files to `FOUNDRY_MEDIA_OUTPUT_DIR` or `FOUNDRY_MEDIA_INPUT_DIR`. Do not make changes that bypass or relax path validation.
- Retry only on HTTP 429 responses, up to 3 total attempts. Discuss with the user before changing this policy.
- When adding or changing environment variables, update `FoundrySettings.cs` along with the environment variables tables in `docs/configuration.md` and `localizations/ko/docs/configuration.md`.

## 6. Code and Documentation Rules

- Follow `.editorconfig` for code formatting.
- Use `FoundryMediaMcp` for the namespace and project name, and `foundry-media` for the published executable, the release archives, and the `~/.foundry-media` settings directory.
- Write comments only where intent needs explanation.
- Avoid unrelated refactoring or creating unnecessary files.
- Write documentation in English (`README.md` for quickstart and `docs/` for detailed reference), keeping commands, paths, and identifiers verbatim. Maintain Korean localizations under `localizations/ko/`.
- When behavior, commands, or settings change, update `README.md`, `docs/`, and `localizations/ko/` in the same commit. If the change affects installation or MCP configuration, also update the two package READMEs.
- Describe changes that affect users under `## Unreleased` in `CHANGELOG.md`. Do not add version sections or change the version of the skills and the plugin, because the release workflow does both and pushes them to `main`.

## 7. Commit Rules

### Atomic Commits

- Include only one logical change per commit. Do not mix features, bug fixes, refactoring, dependency updates, and documentation edits.
- Each commit must build and pass tests independently.
- Keep related code, test, and documentation changes in the same commit.
- When multiple changes are mixed, stage by file or hunk and split them into separate commits.

### Conventional Commits

Follow [Conventional Commits 1.0.0](https://www.conventionalcommits.org/en/v1.0.0/).

```text
<type>[optional scope]: <description>

[optional body]

[optional footer(s)]
```

| type | Purpose |
| --- | --- |
| `feat` | New feature |
| `fix` | Bug fix |
| `refactor` | Code restructuring without behavior changes |
| `perf` | Performance improvement |
| `test` | Adding or updating tests |
| `docs` | Documentation-only changes |
| `build` | Build system, MSBuild properties, or package dependency changes |
| `ci` | CI configuration changes |
| `chore` | Other maintenance tasks |

- Write the subject in imperative English, starting with a lowercase letter and without a trailing period. Keep it within 72 characters.
- Use a scope only when helpful. Examples: `image`, `speech`, `settings`, `http`, `files`, `tests`, `deps`.
- Mark breaking changes with `!` (`feat(speech)!: ...`) and explain them in the body or a `BREAKING CHANGE:` footer.
- Explain why the change was made in the body rather than what was changed.

Examples:

```text
feat(image): add size option to generate_image
fix(http): stop retrying after the third 429 response
build(deps): bump ModelContextProtocol to 2.*
docs: use forward slashes in README paths
```

### Pushing

- Unless requested otherwise, always push to the remote repository (`origin`) after committing.
- Do not push if the user asks to commit only or not to push.
- Fetch and integrate the latest remote changes before pushing. If conflicts occur, resolve them and re-run the build and tests.
- Never force-push (`--force`, `--force-with-lease`) without explicit user approval, especially to `main`.
- If a push fails, report the failure and its cause; never claim the push succeeded.

## 8. Pull Request Rules

- Before creating a PR, integrate the latest changes from the base branch and re-run the build and tests.
- Name branches using `<type>/<short-description>`, such as `feat/image-size-option` or `fix/retry-limit`.
- Follow Conventional Commits for PR titles.
- Include the following in the PR body:
  - What changed and why
  - Verification performed (build, tests, AOT publish status) and any checks not run
  - Links to related issues (if any)
  - Breaking changes or environment variable changes (if any)
- Keep one topic per PR. Split large changes into multiple PRs.
- If a change requires verification against live Azure APIs, state that explicitly in the PR body.
