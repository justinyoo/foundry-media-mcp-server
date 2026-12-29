import assert from "node:assert/strict";
import { existsSync, readFileSync } from "node:fs";
import path from "node:path";
import test from "node:test";
import { platforms, repositoryRoot } from "../scripts/common.mjs";
import { mainManifest } from "../scripts/pack.mjs";

const read = (file) => readFileSync(path.join(repositoryRoot, file), "utf8");

/** GitHub's heading anchors: lowercase, without punctuation, and with hyphens for spaces. */
const anchors = (markdown) =>
  [...markdown.matchAll(/^#+ (.+)$/gm)].map(([, heading]) => heading.toLowerCase().replace(/[^\p{L}\p{N} _-]/gu, "").replaceAll(" ", "-"));

test("NuGet and npm packages support the same platforms", () => {
  const [, rids] = /<ToolPackageRuntimeIdentifiers>(.+)<\/ToolPackageRuntimeIdentifiers>/.exec(read("src/FoundryMediaMcp/FoundryMediaMcp.csproj"));

  assert.deepEqual(platforms.map((platform) => platform.rid).sort(), rids.split(";").sort());
});

test("the MCP Registry accepts the manifest and both packages", () => {
  const { name, description } = JSON.parse(read("src/FoundryMediaMcp/.mcp/server.json"));

  assert.ok(description.length <= 100, `${description.length} characters`);
  // The registry looks for its server name in each published package.
  assert.equal(mainManifest("1.0.0").mcpName, name);
  assert.ok(read("src/FoundryMediaMcp/README.md").includes(`<!-- mcp-name: ${name} -->`));
});

for (const file of ["src/FoundryMediaMcp/README.md", "npm/foundry-media/README.md"]) {
  test(`links in ${file} work outside the repository`, () => {
    const repository = "https://github.com/justinyoo/foundry-media-mcp-server/blob/main/";
    const links = [...read(file).matchAll(/\]\(([^)]+)\)/g)].map(([, link]) => link);
    assert.notEqual(links.length, 0);

    for (const link of links) {
      assert.match(link, /^https:\/\//);
      if (link.startsWith(repository)) {
        const [target, anchor] = link.slice(repository.length).split("#");
        assert.ok(existsSync(path.join(repositoryRoot, target)), link);
        assert.ok(!anchor || anchors(read(target)).includes(anchor), link);
      }
    }
  });
}
