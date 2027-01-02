// Publishes the npm packages in a folder. Versions that are already on npmjs.com are skipped, so a failed run can be repeated.
//
//   node npm/scripts/publish.mjs --version <version> --packages <folder>

import { createHash } from "node:crypto";
import { appendFileSync, readFileSync } from "node:fs";
import path from "node:path";
import { parseArgs } from "node:util";
import { isMain, mainPackage, platforms, run, tarballName } from "./common.mjs";

const registry = "https://registry.npmjs.org";

/** Previews use the latest tag until a stable version exists, because npx and npm install resolve latest. */
export function selectTag(version, publishedVersions) {
  if (!version.includes("-")) {
    return "latest";
  }

  const isPreview = /^[^-]+-preview(\.|$)/.test(version);
  return isPreview && publishedVersions.every((published) => published.includes("-")) ? "latest" : "next";
}

async function getMetadata(name, fetch) {
  const response = await fetch(`${registry}/${encodeURIComponent(name)}`, { headers: { "cache-control": "no-cache" } });
  if (response.status === 404) {
    throw new Error(`${name} is not on npmjs.com. Publish its first version manually, and then register the trusted publisher.`);
  }
  if (!response.ok) {
    throw new Error(`npmjs.com returned HTTP ${response.status} for ${name}.`);
  }

  return response.json();
}

export async function publish({ version, packages }, { fetch = globalThis.fetch, execute = run, log = console.log } = {}) {
  // The main package goes last, so it never refers to platform packages that are not available yet.
  const names = [...platforms.map((platform) => platform.package), mainPackage];
  const pending = [];
  let tag;

  for (const name of names) {
    const file = path.join(packages, tarballName(name, version));
    const integrity = `sha512-${createHash("sha512").update(readFileSync(file)).digest("base64")}`;
    const { versions = {} } = await getMetadata(name, fetch);
    if (name === mainPackage) {
      tag = selectTag(version, Object.keys(versions));
    }

    const published = versions[version];
    if (!published) {
      pending.push({ name, file });
    } else if (published.dist.integrity === integrity) {
      log(`Skipped ${name}@${version}: already published.`);
    } else {
      throw new Error(
        `${name}@${version} is already published with different content. ` +
          "Use 'Re-run failed jobs' so that the packages are not built again, or release a new version.",
      );
    }
  }

  for (const { name, file } of pending) {
    await execute("npm", ["publish", file, "--access", "public", "--tag", tag, "--registry", registry], { stdio: "inherit" });
    log(`Published ${name}@${version} with the tag ${tag}.`);
  }

  return tag;
}

if (isMain(import.meta.url)) {
  const { values } = parseArgs({ options: { version: { type: "string" }, packages: { type: "string" } } });
  if (!values.version || !values.packages) {
    throw new Error("Specify --version and --packages.");
  }

  const tag = await publish(values);
  if (process.env.GITHUB_OUTPUT) {
    appendFileSync(process.env.GITHUB_OUTPUT, `tag=${tag}\n`);
  }
}
