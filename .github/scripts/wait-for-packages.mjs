// Waits until npx and dnx can install a version of the main package and of all platform packages.
//
//   node .github/scripts/wait-for-packages.mjs <version>

import { createWaiter, onNpm, onNuget } from "../../npm/scripts/availability.mjs";
import { isMain, mainPackage, platforms } from "../../npm/scripts/common.mjs";

export const releasedPackages = [
  ...[...platforms.map((platform) => platform.package), mainPackage].map(onNpm),
  ...[...platforms.map(({ rid }) => `${mainPackage}.${rid}`), mainPackage].map(onNuget),
];

if (isMain(import.meta.url)) {
  const [version] = process.argv.slice(2);
  if (!version) {
    throw new Error("Specify the version.");
  }

  await createWaiter(version)(releasedPackages);
}
