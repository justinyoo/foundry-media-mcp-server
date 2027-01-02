// Checks whether npm, npx, and dnx can already install a version. Both registries accept an upload several minutes before that.

import { setTimeout } from "node:timers/promises";

export const npmRegistry = "https://registry.npmjs.org";
const nugetRegistration = "https://api.nuget.org/v3/registration5-gz-semver2";
const nugetContent = "https://api.nuget.org/v3-flatcontainer";

const minute = 60_000;
/** The time limit for everything a script waits for. The jobs in release.yml need a longer timeout. */
export const waitMinutes = 40;

// npm requests the metadata in both forms, and the CDN caches them separately.
const metadataTypes = ["application/json", "application/vnd.npm.install-v1+json; q=1.0, application/json; q=0.8, */*"];

// The CDN and npm keep metadata for this long (max-age=300), even if a request has no-cache.
const metadataMaxAge = 5 * minute;

/** npm requests a scoped package as @scope%2fname. Another spelling could have its own entry in the cache of the CDN. */
export const npmMetadataUrl = (name) => `${npmRegistry}/${name.replace("/", "%2f")}`;

async function request(fetch, url, options = {}) {
  const response = await fetch(url, { ...options, signal: AbortSignal.timeout(minute / 2) });
  if (!response.ok) {
    throw new Error(`HTTP ${response.status} for ${url}`);
  }

  return response;
}

const getJson = async (fetch, url, options) => (await request(fetch, url, options)).json();

async function checkNpm(name, version, { fetch, now }) {
  const url = npmMetadataUrl(name);
  const responses = await Promise.all(metadataTypes.map((accept) => getJson(fetch, url, { headers: { accept } })));
  if (!responses.every(({ versions }) => versions?.[version])) {
    throw new Error("the package metadata does not list the version");
  }
  // Only the first form contains the time at which the version became public.
  const [{ time, versions }] = responses;
  if (!(now() - Date.parse(time?.[version]) >= metadataMaxAge)) {
    throw new Error("caches may still have the package metadata from before the version became public");
  }

  await request(fetch, versions[version].dist.tarball, { method: "HEAD" });
}

async function checkNuget(id, version, { fetch }) {
  const normalized = version.toLowerCase();
  const { items: pages } = await getJson(fetch, `${nugetRegistration}/${id}/index.json`);
  // Packages with many versions have pages in separate files.
  const entries = await Promise.all(pages.map(async (page) => page.items ?? (await getJson(fetch, page["@id"])).items));
  if (!entries.flat().some(({ catalogEntry }) => catalogEntry.version.toLowerCase() === normalized)) {
    throw new Error("the registration index does not list the version");
  }

  const { versions } = await getJson(fetch, `${nugetContent}/${id}/index.json`);
  if (!versions.includes(normalized)) {
    throw new Error("the package content index does not list the version");
  }

  await request(fetch, `${nugetContent}/${id}/${normalized}/${id}.${normalized}.nupkg`, { method: "HEAD" });
}

export const onNpm = (name) => ({ name: `${name} on npmjs.com`, check: (...args) => checkNpm(name, ...args) });
export const onNuget = (id) => ({ name: `${id} on nuget.org`, check: (...args) => checkNuget(id, ...args) });

/** Returns a function that waits until a version of packages can be installed. All calls share one time limit. */
export function createWaiter(version, { fetch = globalThis.fetch, log = console.log, now = Date.now, sleep = setTimeout } = {}) {
  const deadline = now() + waitMinutes * minute;

  return async (packages) => {
    let waiting = packages;
    for (;;) {
      const results = await Promise.allSettled(waiting.map(({ check }) => check(version, { fetch, now })));
      const missing = [];
      for (const [index, { reason }] of results.entries()) {
        const { name } = waiting[index];
        if (reason) {
          missing.push(`- ${name}: ${reason.message}`);
        } else {
          log(`Version ${version} of ${name} can be installed.`);
        }
      }
      if (missing.length === 0) {
        return;
      }
      if (now() >= deadline) {
        throw new Error(
          `Version ${version} of these packages could not be installed within ${waitMinutes} minutes:\n${missing.join("\n")}\n` +
            "If the registry did not reject them, use 'Re-run failed jobs' to continue waiting.",
        );
      }

      waiting = waiting.filter((_, index) => results[index].reason);
      await sleep(minute / 2);
    }
  };
}
