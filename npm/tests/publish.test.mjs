import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import { mkdtempSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import test from "node:test";
import { platforms, tarballName } from "../scripts/common.mjs";
import { publish, selectTag } from "../scripts/publish.mjs";

const version = "1.0.0-preview.20261229-01";
const names = [...platforms.map((platform) => platform.package), "foundry-media"];
const minute = 60_000;

/**
 * Simulates npmjs.com, which makes a version public some minutes after the upload.
 * uploaded contains the versions from an earlier attempt, with the minute at which each one becomes public.
 */
function setUp(t, { uploaded = {}, scanMinutes = () => 3, shortFormDelay = () => 0, rerun = false, failure } = {}) {
  const packages = mkdtempSync(path.join(tmpdir(), "foundry-media-publish-"));
  t.after(() => rmSync(packages, { recursive: true, force: true }));
  for (const name of names) {
    writeFileSync(path.join(packages, tarballName(name, version)), name);
  }

  let time = 0;
  const calls = [];
  const versions = new Map(Object.entries(uploaded));
  const fetch = async (url, { method, headers } = {}) => {
    if (method === "HEAD") {
      return { ok: true, status: 200 };
    }

    const name = decodeURIComponent(url.split("/").at(-1));
    const { publicAt, content = name } = versions.get(name) ?? { publicAt: Infinity };
    const delay = headers.accept?.startsWith("application/vnd.npm.install-v1+json") ? shortFormDelay(name) : 0;
    const metadata = { versions: { "0.0.0-bootstrap": { dist: {} } }, time: {} };
    if (time >= (publicAt + delay) * minute) {
      const integrity = `sha512-${createHash("sha512").update(content).digest("base64")}`;
      metadata.versions[version] = { dist: { integrity, tarball: `${url}/-/package.tgz` } };
      metadata.time[version] = new Date(publicAt * minute).toISOString();
    }
    return { ok: true, status: 200, json: async () => metadata };
  };
  const execute = async (command, args) => {
    const file = path.basename(args[1]);
    const name = names.find((candidate) => tarballName(candidate, version) === file);
    if (failure || versions.has(name)) {
      throw new Error(failure ?? "You cannot publish over the previously published versions");
    }
    versions.set(name, { publicAt: time / minute + scanMinutes(name) });
    calls.push({ file, tag: args[args.indexOf("--tag") + 1], minute: time / minute });
  };
  const options = { fetch, execute, log: () => {}, now: () => time, sleep: async (duration) => (time += duration) };
  return { calls, run: () => publish({ version, packages, rerun }, options), elapsed: () => time / minute };
}

const files = (calls) => calls.map((call) => call.file);
const tarballs = (packageNames) => packageNames.map((name) => tarballName(name, version));

test("previews use latest until a stable version exists", () => {
  const cases = [
    ["1.0.0-preview.20261229-01", ["0.0.0-bootstrap", "1.0.0-preview.20261228-01"], "latest"],
    ["1.0.0-preview", [], "latest"],
    ["1.1.0-preview.1", ["1.0.0-preview.1", "1.0.0"], "next"],
    ["1.0.0-beta.1", [], "next"],
    ["1.0.0-preview2", [], "next"],
    ["1.0.0", ["1.0.0-preview.1"], "latest"],
  ];
  for (const [candidate, publishedVersions, tag] of cases) {
    assert.equal(selectTag(candidate, publishedVersions), tag, candidate);
  }
});

test("publishes the main package after npm can install all platform packages", async (t) => {
  // The last platform package was public 16 minutes after the upload, and the metadata before that stays in caches for 5 minutes.
  const { calls, run } = setUp(t, { scanMinutes: (name) => (name === names[4] ? 16 : 3) });

  assert.equal(await run(), "latest");

  assert.deepEqual(files(calls), tarballs(names));
  assert.deepEqual(calls.map((call) => call.tag), names.map(() => "latest"));
  assert.deepEqual(calls.map((call) => call.minute), [0, 0, 0, 0, 0, 0, 21]);
});

test("waits for both forms of the metadata", async (t) => {
  const { calls, run } = setUp(t, { shortFormDelay: (name) => (name === names[0] ? 10 : 0) });

  await run();

  assert.equal(calls.at(-1).minute, 13);
});

test("does not publish the main package if a platform package does not become public", async (t) => {
  const { calls, run, elapsed } = setUp(t, { scanMinutes: (name) => (name === names[4] ? Infinity : 3) });

  await assert.rejects(run, (error) => {
    assert.match(error.message, /within 40 minutes/);
    assert.deepEqual(names.filter((name) => error.message.includes(`${name} on npmjs.com`)), [names[4]]);
    return true;
  });

  assert.deepEqual(files(calls), tarballs(names.slice(0, -1)));
  assert.equal(elapsed(), 40);
});

test("a repeated run publishes only what is missing", async (t) => {
  const uploaded = { [names[0]]: { publicAt: -60 }, [names[1]]: { publicAt: -60 } };
  const { calls, run } = setUp(t, { uploaded, rerun: true });

  assert.equal(await run(), "latest");

  assert.deepEqual(files(calls), tarballs(names.slice(2)));
});

test("a repeated run waits for versions that are uploaded but not public yet", async (t) => {
  const uploaded = Object.fromEntries(names.map((name, index) => [name, { publicAt: index }]));
  const { calls, run } = setUp(t, { uploaded, rerun: true });

  assert.equal(await run(), "latest");

  assert.deepEqual(calls, []);
});

test("a repeated run fails if the version that becomes public has different content", async (t) => {
  const { calls, run } = setUp(t, { uploaded: { [names[0]]: { publicAt: 4, content: "another build" } }, rerun: true });

  await assert.rejects(run, /already published with different content/);

  assert.deepEqual(calls, []);
});

test("the first run fails at once if npm cannot publish", async (t) => {
  const { run, elapsed } = setUp(t, { failure: "ENEEDAUTH" });

  await assert.rejects(run, /ENEEDAUTH/);

  assert.equal(elapsed(), 0);
});

test("publishes nothing when a published version has different content", async (t) => {
  const { calls, run } = setUp(t, { uploaded: { "foundry-media": { publicAt: -60, content: "another build" } } });

  await assert.rejects(run, /already published with different content/);

  assert.deepEqual(calls, []);
});
