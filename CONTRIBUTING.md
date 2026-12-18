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

To run integration tests against a published Native AOT executable, set `FOUNDRY_MEDIA_MCP_TEST_EXECUTABLE` to the absolute path of the executable and run the tests.

## Native AOT Publishing

Publishing a Native AOT binary locally requires the native compilation tools for the target OS (release binaries are built by CI). See [.NET Native AOT prerequisites](https://learn.microsoft.com/dotnet/core/deploying/native-aot/#prerequisites) for details.

Run each command on its corresponding OS. Native AOT is not intended for cross-compiling from a different OS.

```sh
# Windows
dotnet publish src/FoundryMediaMcp/FoundryMediaMcp.csproj -c Release -r win-x64 --self-contained true -o artifacts/publish/win-x64

# Linux
dotnet publish src/FoundryMediaMcp/FoundryMediaMcp.csproj -c Release -r linux-x64 --self-contained true -o artifacts/publish/linux-x64

# macOS
dotnet publish src/FoundryMediaMcp/FoundryMediaMcp.csproj -c Release -r osx-arm64 --self-contained true -o artifacts/publish/osx-arm64
```

The published executable is located at `artifacts/publish/<RID>/foundry-media-mcp` (with a `.exe` extension on Windows).

## CI and Releases

Pushes to `main` and pull requests run .NET builds and tests on Windows x64, macOS ARM64, and Ubuntu Linux x64, and validate the Bicep templates under `infra/` (`az bicep build` and `az bicep lint`) without live Azure credentials.

To validate the Bicep templates locally without deploying to Azure:

```sh
az bicep build --file infra/main.bicep --stdout > /dev/null
az bicep lint --file infra/main.bicep
```

Pushing a SemVer 2.0.0 tag starting with `v` (such as `v1.0.0` or `v1.0.0-preview`) publishes a release in the following order:

1. Publish and test the Native AOT executable on each operating system.
2. Once all builds and tests pass, package the Windows executable as a ZIP archive and the macOS and Linux executables as `tar.gz` archives, and publish them to GitHub Releases.

`-preview` and `-preview.*` tags retain their names but are published as the latest full release on GitHub. Other prerelease tags are marked as prereleases, and malformed tags do not create a release.

## Submitting Changes

1. Create a branch starting with `feat/`, `fix/`, `docs/`, etc. from the latest `main`.
2. Update the relevant tests and documentation, then run the build and tests.
3. Commit one logical change at a time following [Conventional Commits](https://www.conventionalcommits.org/).
4. In your PR description, include the motivation, verification results and any checks not run, and related issues.
   Describe any breaking changes or environment variable changes as well.

Use the [Bug Report template](.github/ISSUE_TEMPLATE/bug_report.yml) and [Feature Request template](.github/ISSUE_TEMPLATE/feature_request.yml) for bugs and feature requests. See [AGENTS.md](AGENTS.md) for additional development guidelines.
