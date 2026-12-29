#!/usr/bin/env node
"use strict";

// Standard output is reserved for MCP messages, so this file reports problems only on standard error.

const { spawn } = require("node:child_process");
const { constants } = require("node:os");
const { isMusl, muslMessage, resolveExecutable } = require("./resolve.js");

function fail(message) {
  process.stderr.write(`foundry-media: ${message}\n`);
  process.exit(1);
}

let executable;
try {
  executable = resolveExecutable();
} catch (error) {
  fail(error.message);
}

const child = spawn(executable, process.argv.slice(2), { stdio: "inherit" });

for (const signal of ["SIGINT", "SIGTERM", "SIGHUP"]) {
  process.on(signal, () => {
    // Windows sends Ctrl+C to the server as well, and kill() would end it there without a clean shutdown.
    if (process.platform !== "win32") {
      child.kill(signal);
    }
  });
}

child.on("error", (error) => fail(isMusl() ? muslMessage : `Failed to start ${executable}: ${error.message}`));
child.on("exit", (code, signal) => process.exit(code ?? 128 + constants.signals[signal]));
