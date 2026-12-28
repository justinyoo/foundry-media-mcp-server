import { spawn } from "node:child_process";
import { readFileSync, realpathSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

export const repositoryRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../..");
export const mainPackageRoot = path.join(repositoryRoot, "npm/foundry-media");
export const mainPackage = "foundry-media";
export const platforms = JSON.parse(readFileSync(path.join(mainPackageRoot, "platforms.json"), "utf8"));

/** npm pack turns @scope/name into scope-name. */
export const tarballName = (name, version) => `${name.replace("@", "").replace("/", "-")}-${version}.tgz`;

export const isMain = (url) => Boolean(process.argv[1]) && realpathSync(process.argv[1]) === fileURLToPath(url);

/** Returns the arguments of spawn(). npm, npx, dnx, and installed commands are .cmd files on Windows, which need a shell. */
export function commandLine(command, args, options = {}) {
  if (process.platform !== "win32") {
    return [command, args, options];
  }

  const quoted = [command, ...args].map((value) => (/[\s"&|<>^]/.test(value) ? `"${value}"` : value));
  return [quoted.join(" "), [], { ...options, shell: true }];
}

/** Runs a command and returns its standard output. */
export async function run(command, args, options = {}) {
  const child = spawn(...commandLine(command, args, { stdio: ["ignore", "pipe", "inherit"], ...options }));
  let output = "";
  child.stdout?.setEncoding("utf8").on("data", (data) => (output += data));
  const code = await new Promise((resolve, reject) => child.on("error", reject).on("close", resolve));
  if (code !== 0) {
    throw new Error(`${command} ${args.join(" ")} exited with code ${code}.\n${output}`);
  }

  return output;
}
