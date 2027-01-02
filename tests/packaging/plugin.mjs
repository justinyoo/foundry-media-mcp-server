// Installs the plugin in GitHub Copilot CLI, and checks that a session gets the tools and skills with each way to start the server.
// Copilot CLI has empty settings and no sign-in. A local stand-in replaces the model, so nothing is billed.

import assert from "node:assert/strict";
import { cpSync, existsSync, mkdirSync, readFileSync, readdirSync, rmSync, symlinkSync, writeFileSync } from "node:fs";
import { createServer } from "node:http";
import path from "node:path";
import { repositoryRoot, run } from "../../npm/scripts/common.mjs";
import { startRegistry } from "./registry.mjs";

const copilot = path.join(repositoryRoot, ".github/tools/copilot/node_modules/.bin/copilot");
const isWindows = process.platform === "win32";
export const skills = ["foundry-media-generate", "foundry-media-setup"];
/** The answer of a tool without settings, which shows that the server runs. */
export const missingSetting = /FOUNDRY_ENDPOINT is not set\. Run init in a terminal/;

/** Calls generate_image in its first answer, and ends the session in the second one. */
async function startModel() {
  const requests = [];
  const server = createServer(async (request, response) => {
    let body = "";
    for await (const chunk of request) body += chunk;
    if (request.method !== "POST") {
      response.setHeader("content-type", "application/json").end('{"data":[{"id":"stand-in"}]}');
      return;
    }

    const { messages, tools = [], stream } = JSON.parse(body);
    requests.push({ body, last: messages.at(-1), tools: tools.map((tool) => tool.function.name) });
    const name = tools.map((tool) => tool.function.name).find((tool) => tool.endsWith("generate_image"));
    const callsTool = name && messages.at(-1).role !== "tool";
    const message = callsTool
      ? { role: "assistant", content: null, tool_calls: [{ index: 0, id: "call-1", type: "function", function: { name, arguments: '{"prompt":"test"}' } }] }
      : { role: "assistant", content: "Done." };
    const finish = callsTool ? "tool_calls" : "stop";
    const common = { id: "1", created: 1, model: "stand-in", usage: { prompt_tokens: 1, completion_tokens: 1, total_tokens: 2 } };
    if (stream) {
      const event = (choice) => `data: ${JSON.stringify({ ...common, object: "chat.completion.chunk", choices: [{ index: 0, ...choice }] })}\n\n`;
      response.setHeader("content-type", "text/event-stream");
      response.end(`${event({ delta: message, finish_reason: null })}${event({ delta: {}, finish_reason: finish })}data: [DONE]\n\n`);
    } else {
      response.setHeader("content-type", "application/json");
      response.end(JSON.stringify({ ...common, object: "chat.completion", choices: [{ index: 0, message, finish_reason: finish }] }));
    }
  });
  await new Promise((resolve) => server.listen(0, "127.0.0.1", resolve));
  return { requests, url: `http://127.0.0.1:${server.address().port}/v1`, close: () => server.close() };
}

/** Copies the files that Git tracks, and sets their version as a release does. */
export async function createPlugin(folder, version) {
  const files = await run("git", ["ls-files", "-z"], { cwd: repositoryRoot });
  for (const file of files.split("\0").filter((name) => name && existsSync(path.join(repositoryRoot, name)))) {
    cpSync(path.join(repositoryRoot, file), path.join(folder, file));
  }
  await run(process.execPath, [".github/scripts/sync-skill-versions.mjs", version], { cwd: folder });
}

/** Returns the environment for a client with empty settings and package caches. */
export function createEnvironment(home, variables = {}, folders = []) {
  const env = {
    ...Object.fromEntries(
      Object.entries(process.env).filter(
        ([name]) => !/^(ANTHROPIC|AZURE|CLAUDE|CODEX|COPILOT|FAL|FOUNDRY|GEMINI|GH|GITHUB|MAI|OPENAI|SPEECH|VIDEO)_/i.test(name),
      ),
    ),
    HOME: home,
    USERPROFILE: home,
    NUGET_PACKAGES: path.join(home, "nuget-packages"),
    npm_config_cache: path.join(home, "npm-cache"),
    ...variables,
  };
  return withPath(env, (current) => [...folders, current]);
}

function withPath(env, change) {
  const name = Object.keys(env).find((key) => key.toUpperCase() === "PATH");
  return { ...env, [name]: change(env[name]).join(path.delimiter) };
}

/** Returns folders with npx but without dnx. On Linux, /bin can contain dnx as well, so only the shell that npx needs is linked. */
function foldersWithoutDnx(temporary) {
  const node = path.dirname(process.execPath);
  if (isWindows) {
    return [node, path.join(process.env.SystemRoot, "System32")];
  }

  const shell = path.join(temporary, "shell");
  mkdirSync(shell);
  symlinkSync("/bin/sh", path.join(shell, "sh"));
  return [node, shell];
}

/**
 * Installs the plugin, and passes an object to use() that checks sessions. Removes the plugin at the end.
 *
 * @param source Marketplace with the plugin: a folder, or a GitHub repository with an optional #ref.
 * @param answer Expected answer of a tool without settings.
 */
async function withCopilot({ temporary, source, answer = missingSetting }, use) {
  assert.ok(existsSync(copilot), "Run 'npm ci --prefix .github/tools/copilot --ignore-scripts' first.");

  const home = path.join(temporary, "copilot-home");
  const work = path.join(temporary, "copilot-work");
  mkdirSync(home);
  mkdirSync(work);

  const model = await startModel();
  const env = createEnvironment(home, {
    COPILOT_HOME: path.join(home, ".copilot"),
    COPILOT_CACHE_HOME: path.join(home, "cache"),
    COPILOT_AUTO_UPDATE: "false",
    COPILOT_MCP_TOOL_CACHE: "false",
    COPILOT_MODEL: "stand-in",
    COPILOT_OFFLINE: "true",
    COPILOT_PROVIDER_BASE_URL: model.url,
  });

  const checkSession = async (method, sessionEnv) => {
    model.requests.length = 0;
    const logs = path.join(temporary, "copilot-logs", method);
    const output = await run(
      copilot,
      ["-p", "test", "--allow-all-tools", "--stream", "off", "--log-level", "debug", "--log-dir", logs],
      { cwd: work, env: sessionEnv },
    );
    const [first, second] = model.requests;
    const tools = first?.tools.filter((name) => name.startsWith("foundry-media-")) ?? [];
    if (tools.length !== 8) {
      const log = readdirSync(logs)
        .flatMap((file) => readFileSync(path.join(logs, file), "utf8").split("\n"))
        .filter((line) => line.includes("foundry-media") && /mcp/i.test(line))
        .join("\n");
      assert.fail(`Copilot CLI has ${tools.length} tools of the plugin with ${method}.\n${output}\n${log}`);
    }
    for (const skill of skills) {
      assert.ok(first.body.includes(skill), `Copilot CLI did not load ${skill}.`);
    }
    assert.match(JSON.stringify(second.last.content), answer);
    console.log(`Passed: plugin in Copilot CLI with ${method}`);
  };

  try {
    await run(copilot, ["plugin", "marketplace", "add", source], { env });
    await run(copilot, ["plugin", "install", "foundry-media@foundry-media"], { env });
    await use({ home, env, checkSession });
    await run(copilot, ["plugin", "uninstall", "foundry-media"], { env });
    await run(copilot, ["plugin", "marketplace", "remove", "foundry-media"], { env });
  } finally {
    model.close();
  }
}

/**
 * Starts a session for each method of scripts/start-server. Only that method can find the version of the plugin.
 *
 * @param plugin Folder that createPlugin() created.
 * @param installed Folder of an installed foundry-media command with the version of the plugin.
 * @param installedByScript Folder that the install script created, if it ran.
 * @param nugetConfiguration NuGet configuration with the local packages.
 * @param npmPackages Folder with the local npm packages.
 */
export async function checkCopilot({ temporary, plugin, installed, installedByScript, nugetConfiguration, npmPackages }) {
  const registry = await startRegistry(npmPackages);
  try {
    await withCopilot({ temporary, source: plugin }, async ({ home, env, checkSession }) => {
      await checkSession("an installed command", withPath(env, (current) => [installed, current]));
      if (installedByScript) {
        const folder = path.join(home, ".foundry-media/bin");
        cpSync(installedByScript, folder, { recursive: true });
        await checkSession("the install script", env);
        rmSync(folder, { recursive: true, maxRetries: 5 });
      }

      await checkSession("npx", withPath({ ...env, npm_config_registry: registry.url }, () => foldersWithoutDnx(temporary)));
      writeFileSync(path.join(home, "nuget.config"), readFileSync(nugetConfiguration));
      await checkSession("dnx", env);
    });
  } finally {
    registry.close();
  }
}

/**
 * Starts a session with the published server from npmjs.com, and one with the published server from nuget.org.
 *
 * @param source GitHub repository with an optional #ref.
 * @param answer Expected answer of a tool without settings.
 * @param version Expected version of the plugin, if it is known.
 */
export async function checkCopilotFromGitHub({ temporary, source, answer, version }) {
  await withCopilot({ temporary, source, answer }, async ({ env, checkSession }) => {
    if (version) {
      const plugins = await run(copilot, ["plugin", "list"], { env });
      assert.ok(plugins.includes(`foundry-media@foundry-media (v${version})`), `The plugin does not have version ${version}.\n${plugins}`);
    }

    await checkSession("npx", withPath(env, () => foldersWithoutDnx(temporary)));
    await checkSession("dnx", env);
  });
}
