import assert from "node:assert/strict";
import test from "node:test";
import { releasedPackages } from "../../.github/scripts/wait-for-packages.mjs";
import { createWaiter } from "../../npm/scripts/availability.mjs";

const version = "1.0.0-Preview.1";
const minute = 60_000;
const rids = ["win-x64", "win-arm64", "osx-x64", "osx-arm64", "linux-x64", "linux-arm64"];
const npmPlatforms = ["win32-x64", "win32-arm64", "darwin-x64", "darwin-arm64", "linux-x64", "linux-arm64"];

/** Simulates both registries. availableAt returns the minute from which a URL has the new version. */
function setUp(availableAt = () => -60) {
  let time = 0;
  const fetch = async (url, { method } = {}) => {
    const available = time >= availableAt(url) * minute;
    if (method === "HEAD") {
      return { ok: available, status: available ? 200 : 404 };
    }

    let body;
    if (url.startsWith("https://registry.npmjs.org/")) {
      const versions = available ? { [version]: { dist: { tarball: `${url}/-/package.tgz` } } } : {};
      body = { versions, time: available ? { [version]: new Date(availableAt(url) * minute).toISOString() } : {} };
    } else if (url.includes("/registration5-gz-semver2/")) {
      const page = { items: available ? [{ catalogEntry: { version } }] : [] };
      // Packages with many versions have pages in separate files.
      body = url.endsWith("/index.json") ? { items: [{ "@id": url.replace("index.json", "page.json") }] } : page;
    } else {
      body = { versions: available ? [version.toLowerCase()] : [] };
    }
    return { ok: true, status: 200, json: async () => body };
  };
  const waitFor = createWaiter(version, { fetch, log: () => {}, now: () => time, sleep: async (duration) => (time += duration) });
  return { run: () => waitFor(releasedPackages), elapsed: () => time / minute };
}

test("checks the main package and all platform packages on both registries", async () => {
  const { run, elapsed } = setUp(() => Infinity);

  await assert.rejects(run, ({ message }) => {
    const names = [...message.matchAll(/^- (\S+ on \S+):/gm)].map(([, name]) => name);
    assert.deepEqual(names.sort(), [
      "foundry-media on npmjs.com",
      "foundry-media on nuget.org",
      ...npmPlatforms.map((platform) => `@justinyoo/foundry-media-${platform} on npmjs.com`),
      ...rids.map((rid) => `foundry-media.${rid} on nuget.org`),
    ].sort());
    return true;
  });

  assert.equal(elapsed(), 40);
});

test("does not wait for packages that can already be installed", async () => {
  const { run, elapsed } = setUp();

  await run();

  assert.equal(elapsed(), 0);
});

for (const [resource, minutes] of [
  ["https://api.nuget.org/v3/registration5-gz-semver2/foundry-media/page.json", 7],
  ["https://api.nuget.org/v3-flatcontainer/foundry-media.linux-x64/index.json", 7],
  ["https://api.nuget.org/v3-flatcontainer/foundry-media.osx-arm64/1.0.0-preview.1/foundry-media.osx-arm64.1.0.0-preview.1.nupkg", 7],
  ["https://registry.npmjs.org/@justinyoo%2ffoundry-media-linux-x64/-/package.tgz", 7],
  // Caches can have the metadata from before the version became public for 5 more minutes.
  ["https://registry.npmjs.org/@justinyoo%2ffoundry-media-linux-x64", 12],
]) {
  test(`waits for ${resource}`, async () => {
    const { run, elapsed } = setUp((url) => (url === resource ? 7 : -60));

    await run();

    assert.equal(elapsed(), minutes);
  });
}

test("keeps waiting after a failed request", async () => {
  let requests = 0;
  const fetch = async () => {
    requests++;
    throw new TypeError("fetch failed");
  };
  let time = 0;
  const waitFor = createWaiter(version, { fetch, log: () => {}, now: () => time, sleep: async (duration) => (time += duration) });

  await assert.rejects(waitFor([releasedPackages.at(-1)]), /foundry-media on nuget\.org: fetch failed/);

  assert.ok(requests > 1);
});
