// Moves the unreleased notes in CHANGELOG.md to a section for a released tag, and adds every change since the previous release.
//
//   node .github/scripts/update-changelog.mjs <tag>

import { readFileSync, writeFileSync } from "node:fs";
import { isMain } from "../../npm/scripts/common.mjs";
import { findPreviousTag, getReleasedTags, listChanges, repositoryUrl, run } from "./changes.mjs";

const unreleased = /^## Unreleased\n([\s\S]*?)(?=^## |$(?![\s\S]))/m;

/** Reads the notes under each heading. An indented line belongs to the note above it. */
function parseNotes(changelog) {
  const notes = new Map();
  let heading = "";
  for (const line of unreleased.exec(changelog)?.[1].split("\n") ?? []) {
    if (line.startsWith("### ")) {
      heading = line;
    } else if (line.trim()) {
      const entries = notes.get(heading) ?? [];
      if (/^\s/.test(line) && entries.length > 0) {
        entries.push(`${entries.pop()}\n${line}`);
      } else {
        entries.push(line);
      }
      notes.set(heading, entries);
    }
  }

  return notes;
}

const formatNotes = (notes) =>
  [...notes]
    .filter(([, entries]) => entries.length > 0)
    .map(([heading, entries]) => `${heading ? `${heading}\n\n` : ""}${entries.join("\n")}\n\n`)
    .join("");

/** Preview tags contain the date of the release. Other releases use the current date. */
export function getReleaseDate(tag, now = new Date()) {
  const preview = /-preview\.(\d{4})(\d{2})(\d{2})-/.exec(tag);
  return preview ? preview.slice(1).join("-") : now.toISOString().slice(0, 10);
}

export function updateChangelog(changelog, { tag, previousTag, date, changes, changelogAtTag }) {
  if (changelog.includes(`\n## ${tag} (`)) {
    return changelog;
  }
  if (!unreleased.test(changelog)) {
    throw new Error("CHANGELOG.md has no '## Unreleased' section.");
  }

  // main can be ahead of the tag, so notes that were added later stay unreleased.
  const released = parseNotes(changelogAtTag);
  const remaining = parseNotes(changelog);
  for (const [heading, entries] of remaining) {
    remaining.set(heading, entries.filter((entry) => !released.get(heading)?.includes(entry)));
  }

  const range = previousTag ? `compare/${previousTag}...${tag}` : `commits/${tag}`;
  const list = changes.length > 0 ? changes.join("\n") : `No changes since ${previousTag}.`;
  return changelog.replace(
    unreleased,
    () =>
      `## Unreleased\n\n${formatNotes(remaining)}## ${tag} (${date})\n\n${formatNotes(released)}` +
      `### All Changes\n\n${list}\n\n[Compare the code](${repositoryUrl}/${range})\n\n`,
  );
}

if (isMain(import.meta.url)) {
  const [tag] = process.argv.slice(2);
  if (!tag) {
    throw new Error("Specify the tag.");
  }

  const previousTag = findPreviousTag(tag, getReleasedTags());
  const updated = updateChangelog(readFileSync("CHANGELOG.md", "utf8"), {
    tag,
    previousTag,
    date: getReleaseDate(tag),
    changes: listChanges(tag, previousTag),
    changelogAtTag: run("git", "show", `${tag}:CHANGELOG.md`),
  });
  writeFileSync("CHANGELOG.md", `${updated.trimEnd()}\n`);
}
