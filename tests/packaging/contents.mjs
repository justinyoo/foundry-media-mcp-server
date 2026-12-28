// Checks that NuGet and npm packages contain no build paths or debug symbols, and that Linux executables run on the
// distributions named in the documentation. Run it on the computer that built the packages.
//
//   node tests/packaging/contents.mjs <package> [<package> ...]

import { mkdtempSync, readdirSync, readFileSync, rmSync } from "node:fs";
import { homedir, tmpdir } from "node:os";
import path from "node:path";
import { repositoryRoot } from "../../npm/scripts/common.mjs";
import { extract } from "./archive.mjs";

const newestGlibc = 34; // glibc 2.34, documented in the package READMEs
const symbols = /\.(pdb|dbg)$|\.dSYM\b/;
const buildPaths = [repositoryRoot, homedir()].flatMap((folder) => [folder, folder.replaceAll("\\", "/")]);

const packages = process.argv.slice(2);
if (packages.length === 0) {
  throw new Error("Specify at least one package.");
}

const problems = [];
for (const file of packages) {
  const folder = mkdtempSync(path.join(tmpdir(), "foundry-media-contents-"));
  try {
    await extract(path.resolve(file), folder);
    const entries = readdirSync(folder, { recursive: true, withFileTypes: true }).filter((entry) => entry.isFile());
    for (const entry of entries) {
      const name = path.join(entry.parentPath, entry.name);
      const label = `${path.basename(file)}: ${path.relative(folder, name)}`;
      const content = readFileSync(name);
      if (symbols.test(name)) {
        problems.push(`${label} is a debug symbol file.`);
      }
      for (const buildPath of new Set(buildPaths)) {
        if (content.includes(buildPath) || content.includes(Buffer.from(buildPath, "utf16le"))) {
          problems.push(`${label} contains the build path ${buildPath}.`);
        }
      }
      if (content.subarray(0, 4).toString("latin1") === "\x7fELF") {
        const versions = [...content.toString("latin1").matchAll(/GLIBC_2\.(\d+)/g)].map(([, minor]) => Number(minor));
        if (Math.max(...versions) > newestGlibc) {
          problems.push(`${label} needs glibc 2.${Math.max(...versions)}, but the documentation says 2.${newestGlibc}.`);
        }
      }
    }
    console.log(`Checked ${path.basename(file)} (${entries.length} files).`);
  } finally {
    rmSync(folder, { recursive: true, force: true });
  }
}

if (problems.length > 0) {
  throw new Error(problems.join("\n"));
}
