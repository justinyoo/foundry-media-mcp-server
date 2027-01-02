// Installs the plugin in GitHub Copilot CLI, and checks that a session gets the tools and skills with the server from local packages.
// Copilot CLI runs offline with empty settings. A local stand-in replaces the model, so nothing is billed.

import assert from "node:assert/strict";
import { cpSync, existsSync, mkdirSync, readFileSync, readdirSync, rmSync, writeFileSync } from "node:fs";
import { createServer } from "node:http";
import path from "node:path";
import { repositoryRoot, run } from "../../npm/scripts/common.mjs";

const copilot = path.join(repositoryRoot, ".github/tools/copilot/node_modules/.bin/copilot");
const skills = ["foundry-media-generate", "foundry-media-setup"];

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
async function createPlugin(folder, version) {
  const files = await run("git", ["ls-files", "-z"], { cwd: repositoryRoot });
  for (const file of files.split("\0").filter((name) => name && existsSync(path.join(repositoryRoot, name)))) {
    cpSync(path.join(repositoryRoot, file), path.join(folder, file));
  }
  await run(process.execPath, [".github/scripts/sync-skill-versions.mjs", version], { cwd: folder });
}

/**
 * @param installed Folder of an installed foundry-media command with the version.
 * @param nugetConfiguration NuGet configuration with the local packages.
 * @param nugetPackages Folder that NuGet extracts packages to.
 */
export async function checkPlugin({ version, temporary, installed, nugetConfiguration, nugetPackages }) {
  assert.ok(existsSync(copilot), "Run 'npm ci --prefix .github/tools/copilot --ignore-scripts' first.");

  const plugin = path.join(temporary, "plugin");
  const home = path.join(temporary, "plugin-home");
  const work = path.join(temporary, "plugin-work");
  mkdirSync(home);
  mkdirSync(work);
  await createPlugin(plugin, version);

  const model = await startModel();
  const env = {
    ...Object.fromEntries(
      Object.entries(process.env).filter(([name]) => !/^(AZURE|COPILOT|FAL|FOUNDRY|GH|GITHUB|MAI|SPEECH|VIDEO)_/i.test(name)),
    ),
    HOME: home,
    USERPROFILE: home,
    NUGET_PACKAGES: nugetPackages,
    COPILOT_HOME: path.join(home, ".copilot"),
    COPILOT_CACHE_HOME: path.join(home, "cache"),
    COPILOT_AUTO_UPDATE: "false",
    COPILOT_MCP_TOOL_CACHE: "false",
    COPILOT_MODEL: "stand-in",
    COPILOT_OFFLINE: "true",
    COPILOT_PROVIDER_BASE_URL: model.url,
  };
  const pathName = Object.keys(env).find((name) => name.toUpperCase() === "PATH");

  const checkSession = async (method, sessionEnv) => {
    model.requests.length = 0;
    const logs = path.join(temporary, "plugin-logs", method);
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
    assert.match(JSON.stringify(second.last.content), /FOUNDRY_ENDPOINT is not set\. Run init in a terminal/);
    console.log(`Passed: plugin in Copilot CLI with ${method}`);
  };

  try {
    await run(copilot, ["plugin", "marketplace", "add", plugin], { env });
    await run(copilot, ["plugin", "install", "foundry-media@foundry-media"], { env });

    // dnx cannot find the version without the NuGet configuration, so the first session works only with the installed command.
    await checkSession("an installed command", { ...env, [pathName]: `${installed}${path.delimiter}${env[pathName]}` });
    writeFileSync(path.join(plugin, "nuget.config"), readFileSync(nugetConfiguration));
    await checkSession("dnx", env);

    await run(copilot, ["plugin", "uninstall", "foundry-media"], { env });
    await run(copilot, ["plugin", "marketplace", "remove", "foundry-media"], { env });
  } finally {
    model.close();
    rmSync(plugin, { recursive: true, force: true, maxRetries: 5 });
  }
}
