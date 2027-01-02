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

function setUp(t, published = {}) {
  const packages = mkdtempSync(path.join(tmpdir(), "foundry-media-publish-"));
  t.after(() => rmSync(packages, { recursive: true, force: true }));
  for (const name of names) {
    writeFileSync(path.join(packages, tarballName(name, version)), name);
  }

  const calls = [];
  const fetch = async (url) => {
    const name = decodeURIComponent(url.split("/").at(-1));
    const versions = { "0.0.0-bootstrap": { dist: {} }, ...published[name] };
    return { ok: true, status: 200, json: async () => ({ versions }) };
  };
  const execute = (command, args) => {
    calls.push({ file: path.basename(args[1]), tag: args[args.indexOf("--tag") + 1] });
  };
  return { calls, run: () => publish({ version, packages }, { fetch, execute, log: () => {} }) };
}

const release = (content) => ({
  [version]: { dist: { integrity: `sha512-${createHash("sha512").update(content).digest("base64")}` } },
});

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

test("publishes the main package after all platform packages", async (t) => {
  const { calls, run } = setUp(t);

  await run();

  assert.deepEqual(calls, names.map((name) => ({ file: tarballName(name, version), tag: "latest" })));
});

test("a repeated run publishes only what is missing", async (t) => {
  const { calls, run } = setUp(t, { [names[0]]: release(names[0]), [names[1]]: release(names[1]) });

  assert.equal(await run(), "latest");

  assert.deepEqual(calls.map((call) => call.file), names.slice(2).map((name) => tarballName(name, version)));
});

test("publishes nothing when a published version has different content", async (t) => {
  const { calls, run } = setUp(t, { "foundry-media": release("another build") });

  await assert.rejects(run, /already published with different content/);

  assert.deepEqual(calls, []);
});
