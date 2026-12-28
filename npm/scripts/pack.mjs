// Creates the npm packages.
//
//   Main package:      node npm/scripts/pack.mjs --version <version> --output <folder>
//   Platform package:  node npm/scripts/pack.mjs --version <version> --output <folder> --rid <rid> --executable <file>

import { chmodSync, copyFileSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import { parseArgs } from "node:util";
import { isMain, mainPackage, mainPackageRoot, platforms, repositoryRoot, run } from "./common.mjs";

const template = JSON.parse(readFileSync(path.join(mainPackageRoot, "package.json"), "utf8"));

export function mainManifest(version) {
  return {
    ...template,
    version,
    optionalDependencies: Object.fromEntries(platforms.map((platform) => [platform.package, version])),
  };
}

export function platformManifest(platform, version) {
  const { license, author, homepage, repository, bugs } = template;
  return {
    name: platform.package,
    version,
    description: `The ${platform.os}-${platform.cpu} executable of ${mainPackage}.`,
    license,
    author,
    homepage,
    repository: { type: repository.type, url: repository.url },
    bugs,
    os: [platform.os],
    cpu: [platform.cpu],
    ...(platform.libc && { libc: [platform.libc] }),
    files: [platform.executable],
    preferUnplugged: true,
  };
}

export async function pack({ version, output, rid, executable }) {
  const staging = mkdtempSync(path.join(tmpdir(), "foundry-media-pack-"));
  const write = (name, content) => writeFileSync(path.join(staging, name), content);
  const copy = (source, name = path.basename(source)) => copyFileSync(source, path.join(staging, name));

  try {
    copy(path.join(repositoryRoot, "LICENSE"));
    if (rid) {
      const platform = platforms.find((entry) => entry.rid === rid);
      if (!platform) {
        throw new Error(`Unknown runtime identifier: ${rid}`);
      }

      write("package.json", JSON.stringify(platformManifest(platform, version), null, 2));
      write(
        "README.md",
        `# ${platform.package}\n\nThis package contains the ${platform.os}-${platform.cpu} executable of ` +
          `[${mainPackage}](https://www.npmjs.com/package/${mainPackage}). Install \`${mainPackage}\` instead of this package.\n`,
      );
      copy(executable, platform.executable);
      chmodSync(path.join(staging, platform.executable), 0o755);
    } else {
      write("package.json", JSON.stringify(mainManifest(version), null, 2));
      for (const name of ["README.md", ...template.files]) {
        copy(path.join(mainPackageRoot, name));
      }
    }

    mkdirSync(output, { recursive: true });
    const file = await run("npm", ["pack", "--silent", "--pack-destination", path.resolve(output)], { cwd: staging });
    return path.join(output, file.trim());
  } finally {
    rmSync(staging, { recursive: true, force: true });
  }
}

if (isMain(import.meta.url)) {
  const { values } = parseArgs({
    options: { version: { type: "string" }, output: { type: "string" }, rid: { type: "string" }, executable: { type: "string" } },
  });
  if (!values.version || !values.output || Boolean(values.rid) !== Boolean(values.executable)) {
    throw new Error("Specify --version and --output, and --rid together with --executable for a platform package.");
  }

  console.log(await pack(values));
}
