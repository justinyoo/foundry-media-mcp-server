import { execFileSync } from "node:child_process";

export const repositoryUrl = "https://github.com/justinyoo/foundry-media-mcp-server";

export const run = (command, ...args) => execFileSync(command, args, { encoding: "utf8" }).trim();

const lines = (text) => text.split("\n").filter(Boolean);

export const getReleasedTags = () =>
  lines(run("gh", "release", "list", "--exclude-drafts", "--limit", "1000", "--json", "tagName", "--jq", ".[].tagName"));

/** Finds the closest earlier tag that was released. A tag without a release is skipped, so that its changes are not lost. */
export function findPreviousTag(tag, releasedTags, cwd = ".") {
  const git = (...args) => run("git", "-C", cwd, ...args);
  const [previous] = lines(git("tag", "--merged", tag))
    .filter((name) => name !== tag && releasedTags.includes(name))
    .map((name) => ({ name, distance: Number(git("rev-list", "--count", `${name}..${tag}`)) }))
    .sort((a, b) => a.distance - b.distance);
  return previous?.name;
}

/** Lists every commit after the previous tag, including commits that were pushed without a pull request. */
export function listChanges(tag, previousTag, cwd = ".") {
  const range = previousTag ? `${previousTag}..${tag}` : tag;
  return lines(run("git", "-C", cwd, "log", "--no-merges", "--format=%h%x09%s", range)).map((line) => {
    const [commit, subject] = line.split("\t");
    const pullRequest = / \(#(\d+)\)$/.exec(subject);
    return pullRequest
      ? `- ${subject.slice(0, pullRequest.index)} ([#${pullRequest[1]}](${repositoryUrl}/pull/${pullRequest[1]}))`
      : `- ${subject} ([\`${commit}\`](${repositoryUrl}/commit/${commit}))`;
  });
}
