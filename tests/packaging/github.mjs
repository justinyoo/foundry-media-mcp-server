// Installs the plugin from GitHub in GitHub Copilot CLI, Claude Code, Codex, and Gemini CLI, where it starts the published server.
// Run npm ci in .github/tools/copilot and .github/tools/other-clients first. This needs the .NET SDK 10+ and access to GitHub, nuget.org, and npmjs.com.
//
//   node tests/packaging/github.mjs --repository <owner/name> [--ref <commit or branch>] [--version <version>]
//
// Without --ref, this runs the commands in docs/plugin.md. With --version, the plugin must have that version.

import { mkdtempSync, realpathSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import { parseArgs } from "node:util";
import { checkOtherClients } from "./clients.mjs";
import { checkCopilotFromGitHub } from "./plugin.mjs";

const { values } = parseArgs({
  options: { repository: { type: "string" }, ref: { type: "string" }, version: { type: "string" } },
});
const { repository, ref, version } = values;
const source = ref ? `${repository}#${ref}` : repository;
// The published server can be older than the message that tells users to run init.
const answer = /FOUNDRY_ENDPOINT is not set/;
const temporary = realpathSync.native(mkdtempSync(path.join(tmpdir(), "foundry-media-github-")));

try {
  await checkCopilotFromGitHub({ temporary, source, answer, version });
  await checkOtherClients({
    temporary,
    sources: {
      claude: [source],
      codex: ref ? [repository, "--ref", ref] : [repository],
      gemini: [`https://github.com/${repository}`, "--ref", ref ?? "main"],
    },
    answer,
    // The sessions in Copilot CLI already downloaded the server.
    environment: {
      NUGET_PACKAGES: path.join(temporary, "copilot-home/nuget-packages"),
      npm_config_cache: path.join(temporary, "copilot-home/npm-cache"),
    },
  });
} finally {
  rmSync(temporary, { recursive: true, force: true, maxRetries: 5 });
}
