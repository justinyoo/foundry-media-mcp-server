// Installs the server from local packages with every documented method, and runs the test suite against each installed command.
// Then installs the plugin in GitHub Copilot CLI, Claude Code, Codex, and Gemini CLI, where it starts the same packages.
// Build the test project, and run npm ci in .github/tools/copilot and .github/tools/other-clients first. Nothing is downloaded from or sent to the package pages of foundry-media.
//
//   node tests/packaging/install.mjs --version <version> --packages <folder>
//
// <folder> contains nuget, npm, and release, as created by .github/workflows/_build-and-verify.yml.

import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { chmodSync, existsSync, mkdirSync, mkdtempSync, rmSync, writeFileSync } from "node:fs";
import { homedir, tmpdir } from "node:os";
import path from "node:path";
import { createInterface } from "node:readline";
import { fileURLToPath } from "node:url";
import { parseArgs } from "node:util";
import { commandLine, platforms, repositoryRoot, run } from "../../npm/scripts/common.mjs";
import { checkOtherClients, withoutInternet } from "./clients.mjs";
import { checkCopilot, createPlugin } from "./plugin.mjs";
import { startRegistry } from "./registry.mjs";

const { values } = parseArgs({ options: { version: { type: "string" }, packages: { type: "string" } } });
const { version } = values;
const packages = path.resolve(values.packages);
const isWindows = process.platform === "win32";
const host = platforms.find((platform) => platform.os === process.platform && platform.cpu === process.arch);
const temporary = mkdtempSync(path.join(tmpdir(), "foundry-media-install-"));
// NuGet also reads nuget.config from parent folders, so this has a folder of its own.
const nugetConfiguration = path.join(temporary, "nuget-configuration/nuget.config");
const nugetPackages = path.join(temporary, "nuget-packages");
const show = { stdio: ["ignore", "inherit", "inherit"] };

/** Starts a command with empty caches, and checks that only MCP messages reach standard output while it downloads and runs. */
async function checkServer(command, args, env) {
  const child = spawn(
    ...commandLine(command, args, {
      stdio: ["pipe", "pipe", "inherit"],
      env: { ...process.env, ...env, FOUNDRY_MEDIA_ENV_FILE: path.join(temporary, "missing.env") },
    }),
  );
  const exited = new Promise((resolve, reject) => child.on("error", reject).on("close", resolve));
  const send = (message) => child.stdin.write(`${JSON.stringify({ jsonrpc: "2.0", ...message })}\n`);
  send({
    id: 1,
    method: "initialize",
    params: { protocolVersion: "2025-11-25", capabilities: {}, clientInfo: { name: "package-test", version: "1" } },
  });
  send({ method: "notifications/initialized" });
  send({ id: 2, method: "tools/list", params: {} });

  let tools;
  for await (const line of createInterface({ input: child.stdout })) {
    const message = JSON.parse(line);
    if (message.id === 2) {
      tools = message.result.tools;
      child.stdin.end();
    }
  }

  assert.equal(await exited, 0);
  assert.equal(tools?.length, 8);
  console.log(`Passed: ${command} ${args.join(" ")}`);
}

async function installFromNuGet() {
  mkdirSync(path.dirname(nugetConfiguration));
  writeFileSync(
    nugetConfiguration,
    `<configuration>
      <packageSources>
        <clear />
        <add key="local" value="${path.join(packages, "nuget")}" />
        <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
      </packageSources>
      <packageSourceMapping>
        <packageSource key="local"><package pattern="foundry-media" /><package pattern="foundry-media.*" /></packageSource>
        <packageSource key="nuget.org"><package pattern="*" /></packageSource>
      </packageSourceMapping>
    </configuration>`,
  );
  const env = { NUGET_PACKAGES: nugetPackages };
  await checkServer(
    "dnx",
    ["foundry-media", "--prerelease", "--yes", "--verbosity", "quiet", "--configfile", nugetConfiguration],
    env,
  );

  const folder = path.join(temporary, "dotnet-tool");
  await run(
    "dotnet",
    ["tool", "install", "foundry-media", "--prerelease", "--tool-path", folder, "--configfile", nugetConfiguration],
    { ...show, env: { ...process.env, ...env } },
  );
  assert.ok(existsSync(path.join(folder, ".store/foundry-media", version, `foundry-media.${host.rid}`)));
  return path.join(folder, isWindows ? "foundry-media.cmd" : "foundry-media");
}

async function installFromNpm() {
  const registry = await startRegistry(path.join(packages, "npm"));
  try {
    const env = { npm_config_registry: registry.url, npm_config_cache: path.join(temporary, "npm-cache") };
    await checkServer("npx", ["-y", "foundry-media"], env);
    await checkServer("npx", ["-y", `foundry-media@${version}`], env);

    const prefix = path.join(temporary, "npm-global");
    mkdirSync(prefix);
    await run("npm", ["install", "--global", "foundry-media", "--prefix", prefix], { ...show, env: { ...process.env, ...env } });
    const modules = path.join(prefix, isWindows ? "" : "lib", "node_modules");
    const installed = platforms.filter(({ package: name }) =>
      [modules, path.join(modules, "foundry-media/node_modules")].some((folder) => existsSync(path.join(folder, name))),
    );
    assert.deepEqual(installed, [host]);
    return isWindows ? path.join(prefix, "foundry-media.cmd") : path.join(prefix, "bin/foundry-media");
  } finally {
    registry.close();
  }
}

/** Runs the install script with a stand-in for the GitHub CLI that serves the local release archives. */
async function installWithScript() {
  const tools = path.join(temporary, "tools");
  mkdirSync(tools);
  const standIn = path.join(path.dirname(fileURLToPath(import.meta.url)), "gh.mjs");
  if (isWindows) {
    writeFileSync(path.join(tools, "gh.cmd"), `@"${process.execPath}" "${standIn}" %*\r\n`);
  } else {
    writeFileSync(path.join(tools, "gh"), `#!/bin/sh\nexec "${process.execPath}" "${standIn}" "$@"\n`);
    chmodSync(path.join(tools, "gh"), 0o755);
  }

  // PowerShell takes $HOME from the user profile instead of the environment, so on Windows this replaces an installed server.
  const home = isWindows ? homedir() : path.join(temporary, "home");
  const env = { ...process.env, HOME: home, TEST_RELEASE: path.join(packages, "release") };
  const pathName = Object.keys(env).find((name) => name.toUpperCase() === "PATH");
  env[pathName] = `${tools}${path.delimiter}${env[pathName]}`;
  const [command, ...args] = isWindows
    ? ["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", "scripts/install.ps1"]
    : ["bash", "scripts/install.sh"];
  const checkInstall = async (rid, missing) => {
    const output = await run(command, args, { cwd: repositoryRoot, env: { ...env, TEST_RELEASE_WITHOUT: missing } });
    assert.match(output, new RegExp(`Downloaded foundry-media-${rid}\\.`));
    console.log(output);
  };

  if (host.rid === "win-arm64") {
    // The latest release may be older than ARM64 support.
    await checkInstall("win-x64", "foundry-media-win-arm64.zip");
  }
  await checkInstall(host.rid, "");
  return path.join(home, ".foundry-media/bin", host.executable);
}

try {
  const fromNuGet = await installFromNuGet();
  const fromNpm = await installFromNpm();
  const fromScript = !isWindows || process.env.CI ? await installWithScript() : undefined;
  const commands = [fromNuGet, fromNpm, fromScript].filter(Boolean);

  for (const command of commands) {
    console.log(`Testing ${command}`);
    await run("dotnet", ["test", "--project", "tests/FoundryMediaMcp.Tests/FoundryMediaMcp.Tests.csproj", "--no-build"], {
      ...show,
      cwd: repositoryRoot,
      env: { ...process.env, FOUNDRY_MEDIA_TEST_EXECUTABLE: command },
    });
  }

  const plugin = path.join(temporary, "plugin");
  await createPlugin(plugin, version);
  const installed = path.dirname(fromNpm);
  await checkCopilot({
    temporary,
    plugin,
    installed,
    installedByScript: fromScript && path.dirname(fromScript),
    nugetConfiguration,
    npmPackages: path.join(packages, "npm"),
  });
  await checkOtherClients({
    temporary,
    sources: { claude: [plugin], codex: [plugin], gemini: [plugin] },
    environment: withoutInternet,
    folders: [installed],
  });
} finally {
  rmSync(temporary, { recursive: true, force: true, maxRetries: 5 });
}
