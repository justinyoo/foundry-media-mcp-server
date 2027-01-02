import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import { chmodSync, existsSync, mkdirSync, mkdtempSync, readFileSync, realpathSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import test from "node:test";
import { repositoryRoot } from "../../npm/scripts/common.mjs";

const isWindows = process.platform === "win32";
const script = path.join(repositoryRoot, "scripts", isWindows ? "start-server.cmd" : "start-server");
const { version } = JSON.parse(readFileSync(path.join(repositoryRoot, "plugin.json"), "utf8"));
const installScript = `.foundry-media/bin/foundry-media${isWindows ? ".exe" : ""}`;

/** Creates a command that logs its working directory and arguments. An old server does not know --version, and waits for the end of its input. */
function createCommand(file, reportedVersion) {
  mkdirSync(path.dirname(file), { recursive: true });
  if (isWindows) {
    const answer = reportedVersion ? `echo ${reportedVersion}` : "more >nul";
    writeFileSync(
      `${file}.cmd`,
      `@echo off\r\nif "%~1"=="--version" (\r\n  ${answer}\r\n  exit /b 0\r\n)\r\n>>"%CALL_LOG%" echo %CD%: %~f0 %*\r\necho started\r\nexit /b 7\r\n`,
    );
  } else {
    const answer = reportedVersion ? `echo ${reportedVersion}` : "/bin/cat >/dev/null";
    writeFileSync(
      file,
      `#!/bin/sh\nif [ "$1" = --version ]; then ${answer}; exit 0; fi\necho "$(pwd -P): $0 $*" >> "$CALL_LOG"\necho started\nexit 7\n`,
    );
    chmodSync(file, 0o755);
  }
}

/** Runs the script with stand-ins for the installed commands. */
function start(t, { onPath, dotnetTool, fromScript, commands = ["dnx", "npx"] }) {
  const temporary = realpathSync.native(mkdtempSync(path.join(tmpdir(), "foundry media ")));
  t.after(() => rmSync(temporary, { recursive: true, force: true }));
  const home = path.join(temporary, "home");
  const tools = path.join(temporary, "tools");
  mkdirSync(home);
  mkdirSync(tools);
  for (const command of commands) createCommand(path.join(tools, command));
  if (onPath !== undefined) createCommand(path.join(tools, "foundry-media"), onPath);
  if (dotnetTool !== undefined) createCommand(path.join(home, ".dotnet/tools/foundry-media"), dotnetTool);
  if (fromScript !== undefined) createCommand(path.join(home, installScript), fromScript);

  const log = path.join(temporary, "calls");
  const env = { ...process.env, HOME: home, USERPROFILE: home, CALL_LOG: log };
  for (const name of Object.keys(env).filter((key) => key.toUpperCase() === "PATH")) delete env[name];
  env.PATH = isWindows ? `${tools};${path.join(process.env.SystemRoot, "System32")}` : tools;

  const result = spawnSync(isWindows ? `"${script}"` : script, [], { env, encoding: "utf8", input: "", shell: isWindows });
  const calls = existsSync(log) ? readFileSync(log, "utf8").trim().replaceAll(temporary, "").replaceAll("\\", "/") : "";
  const [folder, call] = calls.replaceAll('"', "").replace(/\.cmd\b/, "").split(": ");
  if (call) {
    // The folder of the plugin has a global.json that some versions of dnx follow.
    assert.equal(folder, "/home");
  }
  return { status: result.status, stdout: result.stdout.trim(), stderr: result.stderr, calls: call ?? "" };
}

const dnx = `/tools/dnx foundry-media@${version} --yes --verbosity quiet`;
const npx = `/tools/npx -y foundry-media@${version}`;
const old = null;

test("starts the plugin's own version, wherever it comes from", (t) => {
  const cases = [
    ["installed on PATH", { onPath: version, dotnetTool: version, fromScript: version }, "/tools/foundry-media"],
    [".NET tool that is not on PATH", { dotnetTool: version, fromScript: version }, "/home/.dotnet/tools/foundry-media"],
    ["installed by the script", { fromScript: version }, `/home/${installScript}`],
    ["older one on PATH", { onPath: old, fromScript: version }, `/home/${installScript}`],
    ["older versions only", { onPath: old, dotnetTool: "0.9.0", fromScript: old }, dnx],
    ["older version without dnx", { onPath: old, commands: ["npx"] }, npx],
    ["nothing installed", {}, dnx],
    ["nothing installed, without dnx", { commands: ["npx"] }, npx],
  ];
  for (const [title, options, expected] of cases) {
    // A batch file cannot stand in for the .exe file of the install script.
    if (isWindows && expected.endsWith(installScript)) continue;
    assert.deepEqual(start(t, options), { status: 7, stdout: "started", stderr: "", calls: expected }, title);
  }
});

test("starts another version only when nothing else is available, and says so", (t) => {
  const { stderr, ...result } = start(t, { onPath: old, commands: [] });
  assert.deepEqual(result, { status: 7, stdout: "started", calls: "/tools/foundry-media" });
  assert.match(stderr, /is not version .+ of the plugin/);
});

test("names what to install when no method is available", (t) => {
  const { stderr, ...result } = start(t, { commands: [] });
  assert.deepEqual(result, { status: 1, stdout: "", calls: "" });
  assert.match(stderr, /Install the \.NET SDK 10\+ or Node\.js 22\+/);
});
