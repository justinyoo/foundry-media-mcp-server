"use strict";

const { existsSync } = require("node:fs");
const path = require("node:path");
const platforms = require("./platforms.json");

const muslMessage =
  "Linux distributions based on musl, such as Alpine, are not supported. Use one based on glibc, such as Debian or Ubuntu.";

function isMusl(report = process.report?.getReport()) {
  return process.platform === "linux" && !report?.header?.glibcVersionRuntime;
}

function resolveExecutable({ os = process.platform, cpu = process.arch, musl = isMusl, resolve = require.resolve } = {}) {
  const platform = platforms.find((entry) => entry.os === os && entry.cpu === cpu);
  if (!platform) {
    const supported = platforms.map((entry) => `${entry.os}-${entry.cpu}`).join(", ");
    throw new Error(`${os}-${cpu} is not supported. Supported platforms: ${supported}.`);
  }

  let manifest;
  try {
    manifest = resolve(`${platform.package}/package.json`);
  } catch {
    throw new Error(
      platform.libc && musl()
        ? muslMessage
        : `The package ${platform.package} is missing. Reinstall foundry-media without omitting optional dependencies.`,
    );
  }

  const executable = path.join(path.dirname(manifest), platform.executable);
  if (!existsSync(executable)) {
    throw new Error(`${executable} is missing. Reinstall foundry-media.`);
  }

  return executable;
}

module.exports = { isMusl, muslMessage, resolveExecutable };
