// Stands in for the GitHub CLI in install.mjs. It handles only the commands that the install scripts use.

import { copyFileSync, readdirSync } from "node:fs";
import path from "node:path";

const [, command, ...args] = process.argv.slice(2);
const option = (name) => args[args.indexOf(name) + 1];
const { TEST_RELEASE: release, TEST_RELEASE_WITHOUT: missing } = process.env;
const assets = readdirSync(release).filter((name) => name !== missing);

if (command === "view") {
  console.log(assets.join("\n"));
} else if (command === "download" && assets.includes(option("--pattern"))) {
  copyFileSync(path.join(release, option("--pattern")), path.join(option("--dir"), option("--pattern")));
  console.log(`Downloaded ${option("--pattern")}`);
} else {
  console.error("no assets match the file pattern");
  process.exit(1);
}
