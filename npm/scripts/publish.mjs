// Publishes the npm packages in a folder. Versions that are already on npmjs.com are skipped, so a failed run can be repeated.
//
//   node npm/scripts/publish.mjs --version <version> --packages <folder>

import { createHash } from "node:crypto";
import { appendFileSync, readFileSync } from "node:fs";
import path from "node:path";
import { parseArgs } from "node:util";
import { createWaiter, npmMetadataUrl, npmRegistry, onNpm } from "./availability.mjs";
import { isMain, mainPackage, platforms, run, tarballName } from "./common.mjs";

/** Previews use the latest tag until a stable version exists, because npx and npm install resolve latest. */
export function selectTag(version, publishedVersions) {
  if (!version.includes("-")) {
    return "latest";
  }

  const isPreview = /^[^-]+-preview(\.|$)/.test(version);
  return isPreview && publishedVersions.every((published) => published.includes("-")) ? "latest" : "next";
}

async function getMetadata(name, fetch) {
  const response = await fetch(npmMetadataUrl(name), { headers: { "cache-control": "no-cache" } });
  if (response.status === 404) {
    throw new Error(`${name} is not on npmjs.com. Publish its first version manually, and then register the trusted publisher.`);
  }
  if (!response.ok) {
    throw new Error(`npmjs.com returned HTTP ${response.status} for ${name}.`);
  }

  return response.json();
}

/** Returns whether the version is public, and fails if its content is different. */
function isPublished({ name, integrity }, version, { versions = {} }) {
  const published = versions[version];
  if (published && published.dist.integrity !== integrity) {
    throw new Error(
      `${name}@${version} is already published with different content. ` +
        "Use 'Re-run failed jobs' so that the packages are not built again, or release a new version.",
    );
  }

  return Boolean(published);
}

export async function publish(
  { version, packages, rerun = false },
  { fetch = globalThis.fetch, execute = run, log = console.log, ...clock } = {},
) {
  const names = [...platforms.map((platform) => platform.package), mainPackage];
  const pending = [];
  let tag;

  for (const name of names) {
    const file = path.join(packages, tarballName(name, version));
    const integrity = `sha512-${createHash("sha512").update(readFileSync(file)).digest("base64")}`;
    const metadata = await getMetadata(name, fetch);
    if (name === mainPackage) {
      tag = selectTag(version, Object.keys(metadata.versions ?? {}));
    }

    if (isPublished({ name, integrity }, version, metadata)) {
      log(`Skipped ${name}@${version}: already published.`);
    } else {
      pending.push({ name, file, integrity });
    }
  }

  const waitFor = createWaiter(version, { fetch, log, ...clock });
  for (const { name, file, integrity } of pending) {
    if (name === mainPackage) {
      // npm skips optional dependencies that it cannot find, and npx then keeps the broken installation.
      log("Waiting until the platform packages can be installed.");
      await waitFor(platforms.map((platform) => onNpm(platform.package)));
    }

    try {
      await execute("npm", ["publish", file, "--access", "public", "--tag", tag, "--registry", npmRegistry], { stdio: "inherit" });
    } catch (error) {
      if (!rerun) {
        throw error;
      }

      // The metadata does not show a version that an earlier attempt uploaded until npmjs.com has scanned it.
      log(`Could not publish ${name}@${version}. Waiting in case an earlier attempt already uploaded it.`);
      await waitFor([onNpm(name)]);
      isPublished({ name, integrity }, version, await getMetadata(name, fetch));
      log(`Skipped ${name}@${version}: already published.`);
      continue;
    }

    log(`Published ${name}@${version} with the tag ${tag}.`);
  }

  return tag;
}

if (isMain(import.meta.url)) {
  const { values } = parseArgs({ options: { version: { type: "string" }, packages: { type: "string" } } });
  if (!values.version || !values.packages) {
    throw new Error("Specify --version and --packages.");
  }

  const tag = await publish({ ...values, rerun: Number(process.env.GITHUB_RUN_ATTEMPT) > 1 });
  if (process.env.GITHUB_OUTPUT) {
    appendFileSync(process.env.GITHUB_OUTPUT, `tag=${tag}\n`);
  }
}
