// Writes the notes of a GitHub release: the pull requests from GitHub, and every commit since the previous release.
//
//   node .github/scripts/release-notes.mjs <tag> > <file>

import { findPreviousTag, getReleasedTags, listChanges, run } from "./changes.mjs";

const [tag] = process.argv.slice(2);
if (!tag) {
  throw new Error("Specify the tag.");
}

const previousTag = findPreviousTag(tag, getReleasedTags());
const generated = run(
  "gh",
  ...["api", "repos/{owner}/{repo}/releases/generate-notes", "--jq", ".body", "-f", `tag_name=${tag}`],
  ...(previousTag ? ["-f", `previous_tag_name=${previousTag}`] : []),
);
const changes = listChanges(tag, previousTag);
const since = previousTag ? ` Since ${previousTag}` : "";

console.log(`${generated}\n\n## All Commits${since}\n\n${changes.join("\n") || "None"}`);
