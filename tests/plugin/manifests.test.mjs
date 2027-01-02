import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import { existsSync, readFileSync, readdirSync } from "node:fs";
import path from "node:path";
import test from "node:test";
import { setVersions, versionedFiles } from "../../.github/scripts/sync-skill-versions.mjs";
import { repositoryRoot } from "../../npm/scripts/common.mjs";

const read = (file) => readFileSync(path.join(repositoryRoot, file), "utf8");
const parse = (file) => JSON.parse(read(file));
const skills = readdirSync(path.join(repositoryRoot, "skills"), { withFileTypes: true }).filter((entry) => entry.isDirectory()).map(({ name }) => name);
const schemaUrl = "https://agent-plugins.org/schemas/1.0.0";
const plugin = parse("plugin.json");

test("plugin.json and mcp.json follow Agent Plugins 1.0.0", () => {
  const allowed = ["$schema", "name", "version", "description", "author", "homepage", "repository", "license", "keywords", "extensions"];
  assert.deepEqual(Object.keys(plugin).filter((key) => !allowed.includes(key)), []);
  assert.equal(plugin.$schema, `${schemaUrl}/plugin.schema.json`);
  assert.match(plugin.name, /^(?!.*(?:--|\.\.))[a-z0-9](?:[a-z0-9.-]{0,62}[a-z0-9])?$/);
  assert.deepEqual(Object.keys(plugin.author).filter((key) => !["name", "email", "url"].includes(key)), []);

  // Clients skip a server that has any other field, such as timeout. The server reads its settings from ~/.foundry-media/.env.
  assert.deepEqual(parse("mcp.json"), {
    $schema: `${schemaUrl}/mcp.schema.json`,
    mcpServers: { "foundry-media": { type: "stdio", command: "./scripts/start-server" } },
  });
});

test("the start script can be executed after it is installed from Git", () => {
  const [mode] = execFileSync("git", ["ls-files", "--stage", "scripts/start-server"], { cwd: repositoryRoot, encoding: "utf8" }).split(" ");
  assert.equal(mode, "100755");
  assert.ok(existsSync(path.join(repositoryRoot, "scripts/start-server.cmd")));
});

test("the marketplace offers the plugin and each skill", () => {
  const marketplace = parse("marketplace.json");
  assert.equal(marketplace.name, plugin.name);
  assert.deepEqual(
    marketplace.plugins.map(({ name, source }) => [name, source]),
    [[plugin.name, "./"], ...skills.map((name) => [name, `./skills/${name}`])],
  );
  for (const { name, source, description } of marketplace.plugins.slice(1)) {
    const manifest = parse(path.posix.join(source, "plugin.json"));
    assert.deepEqual([manifest.name, manifest.description, manifest.skills], [name, description, "./"]);
  }
});

test("the manifests for other clients describe the same plugin", () => {
  const claude = parse(".claude-plugin/plugin.json");
  const gemini = parse("gemini-extension.json");
  for (const manifest of [claude, gemini]) {
    assert.deepEqual([manifest.name, manifest.description], [plugin.name, plugin.description]);
    assert.deepEqual(Object.keys(manifest.mcpServers), Object.keys(parse("mcp.json").mcpServers));
  }
  // These clients do not read mcp.json.
  assert.deepEqual(claude.mcpServers["foundry-media"], { command: "${CLAUDE_PLUGIN_ROOT}/scripts/start-server" });
  assert.deepEqual(gemini.mcpServers["foundry-media"], { command: "${extensionPath}/scripts/start-server", cwd: "${extensionPath}" });

  for (const file of [".claude-plugin/marketplace.json", ".cursor-plugin/marketplace.json", ".agents/plugins/marketplace.json"]) {
    const { name, plugins } = parse(file);
    assert.equal(name, plugin.name, file);
    assert.deepEqual(plugins.map((entry) => [entry.name, entry.source.path ?? entry.source]), [[plugin.name, "./"]], file);
  }
});

test("each skill has a 1024x1024 thumbnail", () => {
  for (const name of skills) {
    const png = readFileSync(path.join(repositoryRoot, "skills", name, "thumbnail.png"));
    assert.equal(png.toString("latin1", 1, 4), "PNG", name);
    assert.deepEqual([png.readUInt32BE(16), png.readUInt32BE(20)], [1024, 1024], name);
    assert.match(read(`skills/${name}/thumbnail.svg`), /viewBox="0 0 1024 1024"/, name);
  }
});

test("all files have the same version, and a release updates it everywhere", () => {
  const files = versionedFiles(skills);
  for (const file of files) {
    assert.ok(read(file).includes(plugin.version), `${file} does not have version ${plugin.version}`);
    const updated = setVersions(file, read(file), "9.8.7-test.1");
    assert.ok(updated.includes("9.8.7-test.1") && !updated.includes(plugin.version), file);
  }

  const tracked = execFileSync("git", ["ls-files", "--cached", "--others", "--exclude-standard"], { cwd: repositoryRoot, encoding: "utf8" }).trim().split("\n");
  const manifests = tracked.filter((file) => /(^|\/)(plugin|marketplace|gemini-extension)\.json$/.test(file) && /"version"/.test(read(file)));
  assert.deepEqual(manifests.filter((file) => !files.includes(file)), [], "A release does not update these files");
});
