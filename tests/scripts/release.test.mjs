import assert from "node:assert/strict";
import { mkdtempSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import test from "node:test";
import { findPreviousTag, listChanges, run } from "../../.github/scripts/changes.mjs";
import { getReleaseDate, updateChangelog } from "../../.github/scripts/update-changelog.mjs";
import { getLatestVersion, updateSkillVersion } from "../../.github/scripts/update-skill-versions.mjs";

const url = "https://github.com/justinyoo/foundry-media-mcp-server";

function createRepository(t) {
  const folder = mkdtempSync(path.join(tmpdir(), "foundry-media-release-"));
  t.after(() => rmSync(folder, { recursive: true, force: true }));
  const git = (...args) => run("git", "-C", folder, "-c", "user.name=test", "-c", "user.email=test@example.com", ...args);
  git("init", "--quiet");
  const commit = (subject) => git("commit", "--quiet", "--allow-empty", "--no-gpg-sign", "-m", subject);
  const tag = (name) => git("tag", "--no-sign", name);
  return { folder, git, commit, tag };
}

test("lists pull requests and direct commits since the previous release", (t) => {
  const { folder, git, commit, tag } = createRepository(t);
  commit("feat: first (#1)");
  tag("v1.0.0-preview.1");
  commit("ci: pushed directly");
  commit("feat: second (#2)");
  tag("v1.0.0-preview.2");
  commit("fix: later (#3)");

  const changes = listChanges("v1.0.0-preview.2", "v1.0.0-preview.1", folder);

  const direct = git("rev-parse", "--short", "v1.0.0-preview.2~1");
  assert.deepEqual(changes, [
    `- feat: second ([#2](${url}/pull/2))`,
    `- ci: pushed directly ([\`${direct}\`](${url}/commit/${direct}))`,
  ]);
  assert.equal(listChanges("v1.0.0-preview.1", undefined, folder).length, 1);
});

test("continues from the closest tag that was released", (t) => {
  const { folder, commit, tag } = createRepository(t);
  for (const name of ["v1.0.0-preview.9", "v1.0.0-preview.10", "v1.0.0-preview.11", "v1.0.0-preview.12", "v1.0.0-preview.13"]) {
    commit(name);
    tag(name);
  }
  const released = ["v1.0.0-preview.9", "v1.0.0-preview.10", "v1.0.0-preview.12", "v1.0.0-preview.13"];

  assert.equal(findPreviousTag("v1.0.0-preview.12", released, folder), "v1.0.0-preview.10");
  assert.equal(findPreviousTag("v1.0.0-preview.9", released, folder), undefined);
});

const release = {
  tag: "v1.0.0-preview.20261229-01",
  previousTag: "v1.0.0-preview.20261228-01",
  date: "2026-12-29",
  changes: ["- feat: packages (#16)"],
};
const older = "## v1.0.0-preview.20261228-01 (2026-12-28)\n\n- Older $& note\n";

test("moves the notes in the tag to a new section and keeps later notes unreleased", () => {
  const atTag = `# Changelog\n\n## Unreleased\n\n### Added\n\n- Packages\n  with details\n\n### Fixed\n\n- A bug\n\n${older}`;
  const onMain = atTag.replace("- Packages", "- Added after the tag\n- Packages");

  const updated = updateChangelog(onMain, { ...release, changelogAtTag: atTag });

  assert.equal(
    updated,
    `# Changelog\n\n## Unreleased\n\n### Added\n\n- Added after the tag\n\n` +
      `## v1.0.0-preview.20261229-01 (2026-12-29)\n\n### Added\n\n- Packages\n  with details\n\n### Fixed\n\n- A bug\n\n` +
      `### All Changes\n\n- feat: packages (#16)\n\n` +
      `[Compare the code](${url}/compare/v1.0.0-preview.20261228-01...v1.0.0-preview.20261229-01)\n\n${older}`,
  );
  assert.equal(updateChangelog(updated, { ...release, changelogAtTag: atTag }), updated, "a repeated run changes nothing");
});

test("adds a section for a release without notes", () => {
  const changelog = `# Changelog\n\n## Unreleased\n\n${older}`;

  const updated = updateChangelog(changelog, { ...release, changelogAtTag: changelog });

  assert.match(updated, /^# Changelog\n\n## Unreleased\n\n## v1\.0\.0-preview\.20261229-01 \(2026-12-29\)\n\n### All Changes\n\n- feat/);
});

test("uses the date in a preview tag", () => {
  const now = new Date("2026-12-28T23:00:00Z");

  assert.equal(getReleaseDate("v1.0.0-preview.20261229-01", now), "2026-12-29");
  assert.equal(getReleaseDate("v1.0.0", now), "2026-12-28");
});

test("sets the version of a skill to the newest section of the changelog", () => {
  const changelog = `# Changelog\n\n## Unreleased\n\n- Later\n\n## v1.0.0+build-1 (2026-12-30)\n\n- Notes\n\n${older}`;
  const skill = '---\nname: example\nmetadata:\n  version: "1.0.0-preview.1"\n---\n\n```yaml\n  version: "2"\n```\n';

  assert.equal(updateSkillVersion(skill, getLatestVersion(changelog)), skill.replace("1.0.0-preview.1", "1.0.0"));
  assert.throws(() => updateSkillVersion("---\nname: example\n---\n", "1.0.0"), /no version/);
  assert.throws(() => getLatestVersion("# Changelog\n\n## Unreleased\n"), /no section/);
});
