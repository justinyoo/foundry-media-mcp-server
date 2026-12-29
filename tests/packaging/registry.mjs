import { createHash } from "node:crypto";
import { mkdtempSync, readdirSync, readFileSync, rmSync } from "node:fs";
import { createServer } from "node:http";
import { tmpdir } from "node:os";
import path from "node:path";
import { extract } from "./archive.mjs";

/** Serves the npm packages in a folder on a loopback port, with each version tagged as latest. */
export async function startRegistry(folder) {
  const packages = new Map();
  for (const file of readdirSync(folder).filter((name) => name.endsWith(".tgz"))) {
    const temporary = mkdtempSync(path.join(tmpdir(), "foundry-media-registry-"));
    await extract(path.join(folder, file), temporary);
    const manifest = JSON.parse(readFileSync(path.join(temporary, "package/package.json"), "utf8"));
    rmSync(temporary, { recursive: true, force: true });
    packages.set(manifest.name, { file, manifest, content: readFileSync(path.join(folder, file)) });
  }

  const server = createServer((request, response) => {
    // npm requests a scoped package as /@scope%2fname, and its tarball from the URL below.
    const [, encodedName, tarball] = request.url.split("/");
    const name = decodeURIComponent(encodedName);
    const entry = packages.get(name);
    if (!entry) {
      response.writeHead(404).end("{}");
    } else if (tarball) {
      response.end(entry.content);
    } else {
      const { file, manifest, content } = entry;
      const dist = {
        tarball: `http://${request.headers.host}/${encodeURIComponent(name)}/${file}`,
        integrity: `sha512-${createHash("sha512").update(content).digest("base64")}`,
      };
      response.setHeader("content-type", "application/json");
      response.end(
        JSON.stringify({ name, "dist-tags": { latest: manifest.version }, versions: { [manifest.version]: { ...manifest, dist } } }),
      );
    }
  });
  await new Promise((resolve) => server.listen(0, "127.0.0.1", resolve));
  return { url: `http://127.0.0.1:${server.address().port}/`, close: () => server.close() };
}
