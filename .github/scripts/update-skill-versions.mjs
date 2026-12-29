// Sets the version of every skill to the latest release in CHANGELOG.md.
//
//   node .github/scripts/update-skill-versions.mjs

import { readdirSync, readFileSync, writeFileSync } from "node:fs";
import { isMain } from "../../npm/scripts/common.mjs";

const versionLine = /^( {2}version: ")[^"]*"/m;

/** Reads the newest version section. The packages have no build metadata in their version, so the skills have none either. */
export function getLatestVersion(changelog) {
  const version = /^## v([^\s+]+)/m.exec(changelog)?.[1];
  if (!version) {
    throw new Error("CHANGELOG.md has no section for a version.");
  }

  return version;
}

export function updateSkillVersion(skill, version) {
  if (!versionLine.test(skill)) {
    throw new Error("The skill has no version in its frontmatter.");
  }

  return skill.replace(versionLine, (_, start) => `${start}${version}"`);
}

if (isMain(import.meta.url)) {
  const version = getLatestVersion(readFileSync("CHANGELOG.md", "utf8"));
  for (const folder of readdirSync("skills", { withFileTypes: true }).filter((entry) => entry.isDirectory())) {
    const file = `skills/${folder.name}/SKILL.md`;
    writeFileSync(file, updateSkillVersion(readFileSync(file, "utf8"), version));
  }
}
