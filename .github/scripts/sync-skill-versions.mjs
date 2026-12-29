// Sets the version of every skill to the version of a release.
//
//   node .github/scripts/sync-skill-versions.mjs <version>

import { readdirSync, readFileSync, writeFileSync } from "node:fs";
import { isMain } from "../../npm/scripts/common.mjs";

const versionLine = /^( {2}version: ")[^"]*"/m;

export function setSkillVersion(skill, version) {
  if (!versionLine.test(skill)) {
    throw new Error("The skill has no version in its frontmatter.");
  }

  return skill.replace(versionLine, (_, start) => `${start}${version}"`);
}

if (isMain(import.meta.url)) {
  const [version] = process.argv.slice(2);
  if (!version) {
    throw new Error("Specify the version.");
  }

  for (const folder of readdirSync("skills", { withFileTypes: true }).filter((entry) => entry.isDirectory())) {
    const file = `skills/${folder.name}/SKILL.md`;
    writeFileSync(file, setSkillVersion(readFileSync(file, "utf8"), version));
  }
}
