// Sets the version of every skill and plugin file to the version of a release.
//
//   node .github/scripts/sync-skill-versions.mjs <version>

import { readdirSync, readFileSync, writeFileSync } from "node:fs";
import { isMain } from "../../npm/scripts/common.mjs";

const pluginFiles = [
  "plugin.json",
  "marketplace.json",
  ".claude-plugin/plugin.json",
  ".claude-plugin/marketplace.json",
  "gemini-extension.json",
  "scripts/start-server",
  "scripts/start-server.cmd",
];

const patterns = [
  [/\.json$/, /("version": ")[^"]*(?=")/g],
  [/SKILL\.md$/, /^( {2}version: ")[^"]*(?=")/m],
  [/start-server$/, /^(version=")[^"]*(?=")/m],
  [/start-server\.cmd$/, /^(set "version=)[^"]*(?=")/m],
];

export const versionedFiles = (skills) => [
  ...pluginFiles,
  ...skills.flatMap((name) => [`skills/${name}/SKILL.md`, `skills/${name}/plugin.json`]),
];

/** Returns the text of a file with the new version. */
export function setVersions(file, text, version) {
  const [, pattern] = patterns.find(([name]) => name.test(file));
  if (text.search(pattern) === -1) {
    throw new Error(`${file} has no version.`);
  }

  return text.replace(pattern, (_, start) => `${start}${version}`);
}

if (isMain(import.meta.url)) {
  const [version] = process.argv.slice(2);
  if (!version) {
    throw new Error("Specify the version.");
  }

  const skills = readdirSync("skills", { withFileTypes: true }).filter((entry) => entry.isDirectory()).map(({ name }) => name);
  for (const file of versionedFiles(skills)) {
    writeFileSync(file, setVersions(file, readFileSync(file, "utf8"), version));
  }
}
