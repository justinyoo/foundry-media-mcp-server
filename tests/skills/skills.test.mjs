import assert from "node:assert/strict";
import { existsSync, readFileSync, readdirSync } from "node:fs";
import path from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../..");
const repositoryUrl = "https://github.com/justinyoo/foundry-media-mcp-server/blob/main/";
const read = (file) => readFileSync(path.join(root, file), "utf8").replaceAll("\r\n", "\n");

const skills = readdirSync(path.join(root, "skills"), { withFileTypes: true })
  .filter((entry) => entry.isDirectory())
  .map(({ name }) => ({ name, text: read(`skills/${name}/SKILL.md`) }));
const source = readdirSync(path.join(root, "src/FoundryMediaMcp"))
  .filter((file) => file.endsWith(".cs"))
  .map((file) => read(`src/FoundryMediaMcp/${file}`))
  .join("\n");
const serverTools = [...source.matchAll(/McpServerTool\(Name = "([a-z_]+)"/g)].map(([, name]) => name);

const documents = [
  "docs/plugin.md",
  "docs/skills.md",
  "localizations/ko/docs/plugin.md",
  "localizations/ko/docs/skills.md",
  ...skills.flatMap(({ name }) => [
    `skills/${name}/SKILL.md`,
    `skills/${name}/README.md`,
    `localizations/ko/skills/${name}/README.md`
  ])
];

const inlineCode = (text) =>
  [...text.replace(/^```[\s\S]*?^```/gm, "").matchAll(/`([^`\n]+)`/g)].map(([, code]) => code);
const links = (text) => [...text.matchAll(/\]\(([^)\s]+)\)/g)].map(([, link]) => link);
const anchors = (text) =>
  [...text.matchAll(/^#{1,6} (.+)$/gm)].map(([, heading]) =>
    heading.toLowerCase().replace(/[^\p{L}\p{N} _-]/gu, "").replaceAll(" ", "-"));

test("skills have portable frontmatter that matches their folder", () => {
  assert.ok(skills.length > 0);
  const versions = new Set();
  for (const { name, text } of skills) {
    const frontmatter = /^---\n([\s\S]*?)\n---\n/.exec(text)?.[1] ?? "";
    const keys = [...frontmatter.matchAll(/^([a-z-]+):/gm)].map(([, key]) => key);
    const description = /^description: >-\n((?: {2}.+\n)+)/m.exec(`${frontmatter}\n`)?.[1].replace(/\s+/g, " ").trim();

    assert.deepEqual(keys, ["name", "description", "metadata"], name);
    assert.match(frontmatter, new RegExp(`^name: ${name}$`, "m"));
    const version = /^ {2}version: "(\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?)"$/m.exec(frontmatter)?.[1];
    assert.ok(version, `${name}: no valid version`);
    versions.add(version);
    assert.ok(description?.length > 0 && description.length <= 1024, `${name}: ${description?.length} characters`);
  }
  assert.equal(versions.size, 1, `The skills have different versions: ${[...versions].join(", ")}`);
});

test("skills refer only to tools that the server provides, and cover all of them", () => {
  const mentioned = new Set(skills.flatMap(({ text }) => inlineCode(text)).filter((code) => /^[a-z]+(_[a-z]+)+$/.test(code)));
  assert.deepEqual([...mentioned].sort(), [...serverTools].sort());
});

test("skills refer only to settings that the server reads", () => {
  const settings = new Set(skills.flatMap(({ text }) => text.match(/\b[A-Z][A-Z0-9]*(?:_[A-Z0-9]+)+\b/g) ?? []));
  assert.ok(settings.size > 0);
  for (const setting of settings) {
    assert.ok(source.includes(`"${setting}"`), `${setting} is not a setting of the server`);
  }
});

test("setup skill quotes the errors of the server", () => {
  const { text } = skills.find(({ name }) => name === "foundry-media-setup");
  const rows = /^## Errors\n([\s\S]*?)^## /m.exec(text)[1].split("\n").filter((line) => line.startsWith("| `"));
  assert.ok(rows.length > 0);
  for (const error of rows.flatMap((row) => inlineCode(row.split(" | ")[0]))) {
    assert.ok(source.includes(error), `The server does not report: ${error}`);
  }
});

test("setup skill gives the same commands as the documentation", () => {
  const { text } = skills.find(({ name }) => name === "foundry-media-setup");
  const commands = (markdown) => [...inlineCode(markdown), ...markdown.split("\n").map((line) => line.trim())];
  const documented = new Set(
    ["README.md", "docs/copilot-setup.md", "docs/plugin.md", "npm/foundry-media/README.md", "src/FoundryMediaMcp/README.md"]
      .flatMap((file) => commands(read(file))));

  const used = new Set(commands(text).filter((command) => /^((npx|dnx|npm|dotnet tool|curl|&|"\$HOME\S*) .+|foundry-media init)$/.test(command)));
  assert.equal([...used].filter((command) => command.endsWith(" init")).length, 5);
  for (const command of used) {
    assert.ok(documented.has(command), `Not in the documentation: ${command}`);
  }

  const [, registered] = /^copilot mcp add foundry-media .*-- (.+)$/m.exec(text);
  assert.ok(documented.has(registered), `Not in the documentation: ${registered}`);
});

test("setup skill installs after approval and does not print keys", () => {
  const { text } = skills.find(({ name }) => name === "foundry-media-setup");
  assert.match(text, /A request such as "install the server" is not that approval/);
  assert.match(text, /After the user agrees, run exactly those commands/);
  assert.match(text, /Never add `--json` or `--show-secrets`/);
});

test("skills keep the rules on billing and API keys at the top", () => {
  const callout = (name) => /\n---\n\n((?:>.*\n)+)/.exec(skills.find((skill) => skill.name === name).text)[1].replace(/\n> ?/g, " ");
  assert.match(callout("foundry-media-generate"), /only for clips that the user approved, and never repeat it automatically/);
  assert.match(callout("foundry-media-generate"), /A request such as "make a video" is not that approval/);
  assert.match(callout("foundry-media-setup"), /Never ask for an API key in the conversation/);
});

test("SKILL.md works when it is installed without other files", () => {
  for (const { name, text } of skills) {
    const relative = links(text).filter((link) => !/^(https:\/\/|#)/.test(link));
    assert.deepEqual(relative, [], name);
  }
});

test("links in the skills and their documentation lead to existing files and headings", () => {
  for (const document of documents) {
    for (const link of links(read(document))) {
      const local = link.startsWith(repositoryUrl) ? link.slice(repositoryUrl.length) : null;
      if (local === null && /^https?:/.test(link)) continue;

      const [file, anchor] = (local ?? link).split("#");
      const target = local !== null ? file : file ? path.posix.join(path.posix.dirname(document), file) : document;
      assert.ok(existsSync(path.join(root, target)), `${document}: ${link}`);
      if (anchor) assert.ok(anchors(read(target)).includes(anchor), `${document}: ${link}`);
    }
  }
});
