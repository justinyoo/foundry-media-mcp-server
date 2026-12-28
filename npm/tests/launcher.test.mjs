import assert from "node:assert/strict";
import { spawn, spawnSync } from "node:child_process";
import { copyFileSync, cpSync, mkdirSync, mkdtempSync, rmSync, symlinkSync, writeFileSync } from "node:fs";
import { createRequire } from "node:module";
import { tmpdir } from "node:os";
import path from "node:path";
import test from "node:test";
import { mainPackageRoot, platforms } from "../scripts/common.mjs";

const { resolveExecutable } = createRequire(import.meta.url)("../foundry-media/resolve.js");
const host = platforms.find((platform) => platform.os === process.platform && platform.cpu === process.arch);

/** Installs the launcher in a temporary folder. Node.js itself takes the place of the server, so a script can act as one. */
function install(t, { withPlatformPackage = true, server = "" } = {}) {
  const folder = mkdtempSync(path.join(tmpdir(), "foundry-media-launcher-"));
  t.after(() => rmSync(folder, { recursive: true, force: true }));
  const modules = path.join(folder, "node_modules");
  cpSync(mainPackageRoot, path.join(modules, "foundry-media"), { recursive: true });
  if (withPlatformPackage) {
    const platformPackage = path.join(modules, host.package);
    mkdirSync(platformPackage, { recursive: true });
    writeFileSync(path.join(platformPackage, "package.json"), JSON.stringify({ name: host.package }));
    const executable = path.join(platformPackage, host.executable);
    if (process.platform === "win32") {
      copyFileSync(process.execPath, executable);
    } else {
      symlinkSync(process.execPath, executable);
    }
  }

  const script = path.join(folder, "server.js");
  writeFileSync(script, server);
  return [path.join(modules, "foundry-media/launcher.js"), script];
}

test("passes arguments, standard streams, and the exit code through unchanged", (t) => {
  const args = install(t, {
    server: `
      process.stderr.write(JSON.stringify(process.argv.slice(2)));
      process.stdin.on("data", (data) => process.stdout.write(data));
      process.stdin.on("end", () => process.exit(42));`,
  });

  const result = spawnSync(process.execPath, [...args, "init", "two words", ""], { input: '{"id":1}\n{"id":2}\n', encoding: "utf8" });

  assert.equal(result.stdout, '{"id":1}\n{"id":2}\n');
  assert.equal(result.stderr, '["init","two words",""]');
  assert.equal(result.status, 42);
});

test("lets the server shut down when the launcher is asked to stop", { skip: process.platform === "win32" }, async (t) => {
  for (const signal of ["SIGINT", "SIGTERM", "SIGHUP"]) {
    const args = install(t, {
      server: `
        process.on("${signal}", () => { process.stdout.write("stopped"); process.exitCode = 7; clearInterval(timer); });
        const timer = setInterval(() => {}, 1000);
        process.stdout.write("ready ");`,
    });
    const launcher = spawn(process.execPath, args, { stdio: ["ignore", "pipe", "inherit"] });
    let output = "";
    launcher.stdout.on("data", (data) => {
      output += data;
      if (output === "ready ") {
        launcher.kill(signal);
      }
    });

    const code = await new Promise((resolve) => launcher.on("close", resolve));

    assert.equal(output, "ready stopped", signal);
    assert.equal(code, 7, signal);
  }
});

test("reports a missing platform package on standard error only", (t) => {
  const result = spawnSync(process.execPath, install(t, { withPlatformPackage: false }), { encoding: "utf8" });

  assert.equal(result.status, 1);
  assert.equal(result.stdout, "");
  assert.match(result.stderr, new RegExp(`^foundry-media: The package ${host.package} is missing`));
});

test("explains why a platform is not supported", () => {
  const resolve = () => {
    throw new Error("Cannot find module");
  };

  assert.throws(() => resolveExecutable({ os: "freebsd", cpu: "x64" }), /freebsd-x64 is not supported.*win32-arm64/);
  assert.throws(() => resolveExecutable({ os: "linux", cpu: "x64", musl: () => true, resolve }), /Alpine/);
  assert.throws(() => resolveExecutable({ os: "linux", cpu: "x64", musl: () => false, resolve }), /@justinyoo\/foundry-media-linux-x64 is missing/);
});
