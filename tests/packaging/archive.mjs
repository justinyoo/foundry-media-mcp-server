import { mkdirSync } from "node:fs";
import path from "node:path";
import { run } from "../../npm/scripts/common.mjs";

/** Extracts a .nupkg or .tgz file with the tools that every GitHub runner has. */
export async function extract(archive, folder) {
  mkdirSync(folder, { recursive: true });
  if (process.platform === "win32") {
    // Git for Windows adds a tar that cannot read ZIP files, so this uses the one in Windows.
    await run(path.join(process.env.SystemRoot, "System32/tar.exe"), ["-xf", archive, "-C", folder]);
  } else if (archive.endsWith(".nupkg")) {
    await run("unzip", ["-q", archive, "-d", folder]);
  } else {
    await run("tar", ["-xzf", archive, "-C", folder]);
  }
}
