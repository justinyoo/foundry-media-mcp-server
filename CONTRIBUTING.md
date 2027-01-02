# Contributing

Before contributing, please review the [Code of Conduct](CODE_OF_CONDUCT.md). Report security vulnerabilities following the [Security Policy](SECURITY.md) instead of opening a public issue.

## Development Environment

Install the .NET SDK specified in `global.json`, then run the following commands from the repository root:

```sh
dotnet restore FoundryMediaMcp.slnx
dotnet build FoundryMediaMcp.slnx
dotnet test --solution FoundryMediaMcp.slnx
```

## Testing

You can also run an individual test project:

```sh
dotnet test --project tests/FoundryMediaMcp.Tests/FoundryMediaMcp.Tests.csproj
```

Tests use temporary directories and a loopback mock server and do not send requests to live services. When integration tests launch the MCP server, existing Foundry and Speech credential and endpoint environment variables are stripped.

Do not pass real Azure credentials to test processes. Calling live Foundry or Speech APIs can incur charges.

To run integration tests against a published Native AOT executable, set `FOUNDRY_MEDIA_TEST_EXECUTABLE` to the absolute path of the executable and run the tests.

The server must also work on Linux without `libicu`, which most development computers and the CI runners have. On Linux with Docker, `bash tests/without-libicu.sh <executable>` runs the same tests with the published executable in a container without it.

On macOS, set `TMPDIR` to its physical path (under `/private/var`) before you run the tests. The default path contains a symbolic link, which makes tests that compare paths fail.

The npm launcher, the packaging scripts, and the release scripts need [Node.js](https://nodejs.org/) 22 or later and have their own tests:

```sh
node --test "npm/tests/*.test.mjs" "tests/scripts/*.test.mjs"
```

## Agent Skills

Each folder in `skills/` contains the instructions for agents (`SKILL.md`), a README for people, and an evaluation (`evals/<skill-name>/eval.yaml`). It also contains `plugin.json`, which makes the skill available as a separate plugin, and `thumbnail.png`, which catalogs can display. To change a thumbnail, edit `thumbnail.svg` and export it as a PNG file of 1024×1024 pixels. `SKILL.md` has to work when it is installed alone, so link to other files with full GitHub URLs. Do not repeat model limits or parameters that the tool descriptions already contain. Do not change `version` in the frontmatter, because the release workflow sets it to the version of the latest release.

The tests compare tool names, settings, error messages, and links with the server and the documentation. [Vally](https://microsoft.github.io/vally/) checks the format of the skills and evaluations:

```sh
node --test "tests/skills/*.test.mjs"
npm ci --prefix .github/tools/vally --ignore-scripts
.github/tools/vally/node_modules/.bin/vally lint skills --strict
.github/tools/vally/node_modules/.bin/vally lint --eval-spec skills --strict
```

To try a skill in GitHub Copilot CLI before you commit it, register the folder with `copilot skill add ./skills`, and remove it later with `copilot skill remove ./skills`.

CI does not run the evaluations, because they use an AI model for the agent and for grading. The MCP server is not connected while they run, so they do not create media. To run one yourself:

```sh
.github/tools/vally/node_modules/.bin/vally eval --eval-spec skills/foundry-media-setup/evals/foundry-media-setup/eval.yaml --skill-dir skills
```

Update Vally manually in `.github/tools/vally`, because [Dependabot cannot update npm packages under `.github`](https://github.com/dependabot/dependabot-core/issues/15721).

## Agent Plugin

The repository root is the plugin:

- `plugin.json` describes the plugin, and `marketplace.json` makes it available for installation.
- `mcp.json` starts the server with `scripts/start-server`. On Windows, clients run `scripts/start-server.cmd` instead.
- Codex and Cursor read the same `plugin.json` and `mcp.json`, but have their own marketplace files in `.agents/plugins/` and `.cursor-plugin/`.
- Claude Code uses `.claude-plugin/`, and Gemini CLI uses `gemini-extension.json`. Both contain their own definition of the server.

Do not change the versions in these files, because the release workflow sets them.

The tests check the manifests, the versions, and the order in which the start scripts choose a method:

```sh
node --test "tests/plugin/*.test.mjs"
```

To try the plugin in GitHub Copilot CLI without changing your own settings, use temporary folders. With these commands, Copilot CLI loads the plugin directly from your working copy:

```sh
export COPILOT_HOME="$(mktemp -d)" COPILOT_CACHE_HOME="$(mktemp -d)"
copilot plugin marketplace add .
copilot plugin install foundry-media@foundry-media
copilot mcp get foundry-media
```

[`tests/packaging/install.mjs`](#nuget-and-npm-packages) also installs the plugin in the clients below. These tests need neither a sign-in nor a model.

| Client | Pinned in | What the test checks |
|---|---|---|
| GitHub Copilot CLI | `.github/tools/copilot` | A session gets the tools and skills, and a tool answers. Repeated for each way to start the server: an installed command, the install script, `npx`, and `dnx`. |
| Codex | `.github/tools/other-clients` | A session gets the tools and skills, and a tool answers. |
| Claude Code and Gemini CLI | `.github/tools/other-clients` | The client connects to the server and finds the skills. |

[`tests/packaging/github.mjs`](tests/packaging/github.mjs) installs the plugin from GitHub in the same clients, where it starts the published server from nuget.org or npmjs.com. Changes to the server are therefore tested only by `install.mjs`. Push your commit first, and then run:

```sh
npm ci --prefix .github/tools/copilot --ignore-scripts
npm ci --prefix .github/tools/other-clients --ignore-scripts
node tests/packaging/github.mjs --repository justinyoo/foundry-media-mcp-server --ref "$(git rev-parse HEAD)"
```

Update the pinned versions manually, for the same reason as Vally. Version 1.0.129 of Copilot CLI does not start on Intel Macs, so check that a new version starts there before you pin it.

## Native AOT Publishing

Publishing a Native AOT binary locally requires the native compilation tools for the target OS (release binaries are built by CI). See [.NET Native AOT prerequisites](https://learn.microsoft.com/dotnet/core/deploying/native-aot/#prerequisites) for details.

Run each command on its corresponding OS. Native AOT is not intended for cross-compiling from a different OS. The supported runtime identifiers are `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `osx-x64`, and `osx-arm64`.

```sh
# Windows
dotnet publish src/FoundryMediaMcp/FoundryMediaMcp.csproj -c Release -r win-x64 --self-contained true -o artifacts/publish/win-x64

# Linux
dotnet publish src/FoundryMediaMcp/FoundryMediaMcp.csproj -c Release -r linux-x64 --self-contained true -o artifacts/publish/linux-x64

# macOS
dotnet publish src/FoundryMediaMcp/FoundryMediaMcp.csproj -c Release -r osx-arm64 --self-contained true -o artifacts/publish/osx-arm64
```

The published executable is located at `artifacts/publish/<RID>/foundry-media` (with a `.exe` extension on Windows).

## NuGet and npm Packages

Each registry has a main package named `foundry-media` and one package per platform with the Native AOT executable. The main package selects the package for the user's computer.

| Registry | Main package | Platform packages |
|---|---|---|
| NuGet | `foundry-media` | `foundry-media.<RID>`, such as `foundry-media.osx-arm64` |
| npm | `foundry-media` | `@justinyoo/foundry-media-<os>-<cpu>`, such as `@justinyoo/foundry-media-darwin-arm64` |

The npm platform packages have a scope because npm rejects names such as `foundry-media-win32-x64` as spam. Users install only `foundry-media`, so they do not need these names.

The runtime identifiers are listed in `src/FoundryMediaMcp/FoundryMediaMcp.csproj` for NuGet and in `npm/foundry-media/platforms.json` for npm. The package pages show `src/FoundryMediaMcp/README.md` and `npm/foundry-media/README.md`, so links in these files must be absolute URLs.

To create and test the packages for your own computer, run the following commands from the repository root. This example is for macOS ARM64:

```sh
rid=osx-arm64
version=0.0.0-dev
project=src/FoundryMediaMcp/FoundryMediaMcp.csproj

# Platform packages and the release archive
dotnet publish $project -c Release -r $rid --self-contained true -p:Version=$version -o artifacts/publish/$rid
dotnet pack $project -c Release -r $rid -p:Version=$version -o artifacts/packages/nuget
node npm/scripts/pack.mjs --version $version --output artifacts/packages/npm --rid $rid --executable artifacts/publish/$rid/foundry-media
mkdir -p artifacts/packages/release
tar -czf artifacts/packages/release/foundry-media-$rid.tar.gz -C artifacts/publish/$rid .

# Main packages
dotnet pack $project -c Release -p:Version=$version -o artifacts/packages/nuget
node npm/scripts/pack.mjs --version $version --output artifacts/packages/npm

# Check for build paths and debug symbols, and then install with every method and run the test suite
node tests/packaging/contents.mjs artifacts/packages/nuget/* artifacts/packages/npm/*
dotnet build tests/FoundryMediaMcp.Tests/FoundryMediaMcp.Tests.csproj
npm ci --prefix .github/tools/copilot --ignore-scripts
npm ci --prefix .github/tools/other-clients --ignore-scripts
node tests/packaging/install.mjs --version $version --packages artifacts/packages
```

`install.mjs` uses temporary folders and a local npm registry. It publishes nothing and does not change an installed server, except in CI on Windows.

## CI and Releases

| Workflow | Runs on | Purpose |
|---|---|---|
| `_build-and-verify.yml` | Called by `ci.yml` and `release.yml` | Builds, tests, packs, and installs the server on all six platforms, and validates the Bicep templates and Agent Skills |
| `_check-plugin.yml` | Called by `ci.yml` and `release.yml` | Installs the plugin from GitHub on all six platforms, and starts the published server |
| `ci.yml` | Pushes to `main` and pull requests | Runs `_build-and-verify.yml` and `_check-plugin.yml` |
| `release.yml` | Tags | Runs `_build-and-verify.yml`, publishes the release, and then runs `_check-plugin.yml` |

The Bicep templates under `infra/` are validated with `az bicep build` and `az bicep lint`, without live Azure credentials. To validate them locally without deploying to Azure:

```sh
az bicep build --file infra/main.bicep --stdout > /dev/null
az bicep lint --file infra/main.bicep
```

### Releasing a Version

Pushing a SemVer 2.0.0 tag starting with `v` (such as `v1.0.0` or `v1.0.0-preview`) publishes a release in the following order. The packages use the version in the tag.

1. Build and test the Native AOT executables on all six platforms, and then install and test the packages and the plugin there.
2. Record the build provenance of the packages and archives.
3. Wait for approval in the `release` environment. On the page of the workflow run, approve the deployment for both `Publish to nuget.org` and `Publish to npmjs.com`.
4. Publish to nuget.org and npmjs.com with trusted publishing (OIDC). In each registry, the platform packages go first and the main package goes last. npmjs.com [scans every upload](https://github.blog/changelog/2026-07-28-npm-publish-time-malware-scanning-and-dual-use-metadata/) before the version becomes public, usually for about five minutes and in no fixed order, so the main package waits until npm can install all six platform packages. Otherwise, `npx` would install the main package without the executable and keep using that installation.
5. Register both packages in the [MCP Registry](https://registry.modelcontextprotocol.io) as `io.github.justinyoo/foundry-media-mcp-server`. This waits until nuget.org has validated the new version, and does not hold up the steps below.
6. Create the GitHub release with a ZIP archive for each Windows platform and a `tar.gz` archive for each macOS and Linux platform.
7. If the release has the `latest` tag on npmjs.com, set the version of the skills and the plugin to the version of the release, and push the change directly to `main`. This step first waits until `npx` and `dnx` can install the main package and all platform packages from both registries, because the plugin starts exactly that version. Other releases skip this step, so that a beta does not reach everyone who uses the plugin.
8. Move the notes under `## Unreleased` in `CHANGELOG.md` to a section for the version, and push the change directly to `main`.
9. If step 7 changed the version, install the plugin from `main` on all six platforms and check that it starts the new version. The release is already published at this point, so if this check fails, fix the plugin on `main`.

Steps 4 and 7 each wait up to 40 minutes, and then fail with a list of the packages that cannot be installed yet. The conditions are in [`npm/scripts/availability.mjs`](npm/scripts/availability.mjs). To check them for a published version, run `node .github/scripts/wait-for-packages.mjs <version>`.

The release notes and the new section in `CHANGELOG.md` list every commit since the previous release, including commits that were pushed without a pull request. If an earlier tag did not result in a release, its changes are included in the next one.

To preview the release notes of an existing tag, run `node .github/scripts/release-notes.mjs <tag>`. This requires the GitHub CLI and changes nothing.

The tag determines how the version is published:

| Tag | npm tag | GitHub release |
|---|---|---|
| Stable, such as `v1.0.0` | `latest` | Latest |
| `-preview` or `-preview.*` | `latest` until a stable version is on npm, then `next` | Latest |
| Other prereleases, such as `v1.0.0-beta.1` | `next` | Prerelease |
| With build metadata, such as `v1.0.0+build-1` | Not published to nuget.org, npmjs.com, or the MCP Registry | Same as without build metadata |

Malformed tags do not create a release.

**If publishing fails**, select **Re-run failed jobs** on the page of the workflow run. Versions that are already published are skipped, and the GitHub release is created only after both registries succeed. Do not select **Re-run all jobs**: it builds the packages again, and npm publishing stops if a published version has different content. A published version cannot be replaced, so release a new version if a package itself has a problem.

If a job stopped because packages could not be installed in time, first check whether the registry rejected a package or holds it for review. If not, **Re-run failed jobs** continues to wait, including for npm packages that are uploaded but not public yet. npm can reject a second upload of such a package, so a repeated run does not stop at an npm error right away. It first waits up to 40 minutes for the package to become public.

### Setting Up Trusted Publishing

This is needed only once, before the first release. No API keys or npm tokens are stored in the repository.

1. **npm names**: Trusted publishing works only for packages that already exist, so publish a placeholder version of all seven npm packages manually.
2. **GitHub**: Create an environment named `release`. Add required reviewers, allow only `v*` tags to deploy, and add the secret `NUGET_USER` with the profile name of the nuget.org account.
3. **nuget.org**: Under **Trusted Publishing**, add a policy with the owner `justinyoo`, the repository `foundry-media-mcp-server`, the workflow file `release.yml`, and the environment `release`. Allow new packages and new versions for `foundry-media*`.
4. **npm**: Register the workflow for each package. This requires npm 11.15.0 or later and two-factor authentication. A registration expires if nothing is published within two days, so do this right before you push the tag.

   ```sh
   for package in foundry-media @justinyoo/foundry-media-{win32,darwin,linux}-{x64,arm64}; do
     npm trust github "$package" --repo justinyoo/foundry-media-mcp-server --file release.yml --env release --allow-publish --yes
     sleep 2
   done
   ```

5. After the first release succeeds, open the settings of each npm package and set **Publishing access** to **Require two-factor authentication and disallow tokens**.

If you rename `release.yml` or the `release` environment, register the new name in both registries.

The MCP Registry needs no setup, because it confirms the `io.github.justinyoo` namespace with the identity of the workflow. It also looks for the server name in each published package: `mcpName` in `npm/foundry-media/package.json` and the `mcp-name` comment in `src/FoundryMediaMcp/README.md`. Both must match `name` in `src/FoundryMediaMcp/.mcp/server.json`. Registered versions cannot be changed or fully removed.

## Submitting Changes

1. Create a branch starting with `feat/`, `fix/`, `docs/`, etc. from the latest `main`.
2. Update the relevant tests and documentation, then run the build and tests.
3. Describe changes that affect users under `## Unreleased` in `CHANGELOG.md`. Do not add version sections, because the release workflow creates them.
4. Commit one logical change at a time following [Conventional Commits](https://www.conventionalcommits.org/).
5. In your PR description, include the motivation, verification results and any checks not run, and related issues.
   Describe any breaking changes or environment variable changes as well.

Use the [Bug Report template](.github/ISSUE_TEMPLATE/bug_report.yml) and [Feature Request template](.github/ISSUE_TEMPLATE/feature_request.yml) for bugs and feature requests. See [AGENTS.md](AGENTS.md) for additional development guidelines.
