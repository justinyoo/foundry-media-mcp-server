// Installs the plugin in Claude Code, Codex, and Gemini CLI, and checks that each client starts the server and finds the skills.
// The clients have empty settings and no sign-in. Codex calls a tool with a local stand-in for the model.

import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { existsSync, mkdirSync, realpathSync, writeFileSync } from "node:fs";
import { createServer } from "node:http";
import path from "node:path";
import { commandLine, repositoryRoot, run as runCommand } from "../../npm/scripts/common.mjs";
import { createEnvironment, missingSetting, skills } from "./plugin.mjs";

const modules = path.join(repositoryRoot, ".github/tools/other-clients/node_modules");

const unreachable = "http://127.0.0.1:9";
const localAddresses = "127.0.0.1,localhost";
/** Environment variables that keep a client from the internet. */
export const withoutInternet = {
  HTTP_PROXY: unreachable,
  HTTPS_PROXY: unreachable,
  NO_PROXY: localAddresses,
  http_proxy: unreachable,
  https_proxy: unreachable,
  no_proxy: localAddresses,
};

/** Returns a function that runs a client, and returns everything that it wrote. */
function createClient(name, { temporary, environment, folders }, variables = {}) {
  const home = path.join(temporary, `${name}-home`);
  const work = path.join(temporary, `${name}-work`);
  mkdirSync(home);
  mkdirSync(work);
  const env = createEnvironment(home, { ...environment, ...variables }, folders);
  const cwd = realpathSync.native(work);

  const runClient = async (...args) => {
    const child = spawn(...commandLine(path.join(modules, ".bin", name), args, { cwd, env, stdio: ["ignore", "pipe", "pipe"], timeout: 180_000 }));
    let output = "";
    for (const stream of [child.stdout, child.stderr]) {
      stream.setEncoding("utf8").on("data", (data) => (output += data));
    }
    const code = await new Promise((resolve, reject) => child.on("error", reject).on("close", resolve));
    assert.equal(code, 0, `${name} ${args.join(" ")} exited with code ${code}.\n${output}`);
    return output;
  };
  return { home, cwd, run: runClient };
}

const assertSkills = (output) => {
  for (const skill of skills) {
    assert.ok(output.includes(skill), `${skill} is missing.\n${output}`);
  }
};

async function checkClaudeCode(options) {
  // npm ci --ignore-scripts leaves out this script, which puts the executable for the platform in place.
  await runCommand(process.execPath, [path.join(modules, "@anthropic-ai/claude-code/install.cjs")]);

  const configuration = path.join(options.temporary, "claude-home", ".claude");
  const { cwd, run } = createClient("claude", options, {
    CLAUDE_CONFIG_DIR: configuration,
    CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC: "1",
    DISABLE_AUTOUPDATER: "1",
  });
  // Claude Code starts servers only in folders that the user trusts.
  const trusted = { hasTrustDialogAccepted: true };
  mkdirSync(configuration);
  writeFileSync(
    path.join(configuration, ".claude.json"),
    JSON.stringify({ projects: { [cwd]: trusted, [cwd.replaceAll("\\", "/")]: trusted } }),
  );

  await run("plugin", "marketplace", "add", ...options.sources.claude);
  await run("plugin", "install", "foundry-media@foundry-media");
  assertSkills(await run("plugin", "details", "foundry-media@foundry-media"));
  assert.match(await run("mcp", "list"), /foundry-media: .*start-server.* Connected/);
  await run("plugin", "uninstall", "foundry-media@foundry-media");
}

/** Calls generate_image in its first answer, and ends the session in the second one. */
async function startResponsesModel() {
  const requests = [];
  const server = createServer(async (request, response) => {
    let body = "";
    for await (const chunk of request) body += chunk;
    if (request.method !== "POST") {
      response.setHeader("content-type", "application/json").end('{"data":[],"models":[]}');
      return;
    }

    const { input, tools = [] } = JSON.parse(body);
    const available = tools.flatMap((tool) =>
      tool.type === "namespace" ? tool.tools.map(({ name }) => ({ namespace: tool.name, name })) : [{ name: tool.name }],
    );
    const ours = available.filter(({ namespace = "", name }) => `${namespace}${name}`.includes("foundry_media"));
    requests.push({ body, last: input.at(-1), tools: ours });
    const tool = requests.length === 1 && ours.find(({ name }) => name.endsWith("generate_image"));
    const item = tool
      ? { type: "function_call", id: "item-1", call_id: "call-1", ...tool, arguments: '{"prompt":"test"}', status: "completed" }
      : { type: "message", id: "item-2", role: "assistant", status: "completed", content: [{ type: "output_text", text: "Done.", annotations: [] }] };
    const id = `response-${requests.length}`;
    const usage = {
      input_tokens: 1,
      input_tokens_details: { cached_tokens: 0 },
      output_tokens: 1,
      output_tokens_details: { reasoning_tokens: 0 },
      total_tokens: 2,
    };
    const event = (type, data) => `event: ${type}\ndata: ${JSON.stringify({ type, ...data })}\n\n`;
    response.setHeader("content-type", "text/event-stream");
    response.end(
      event("response.created", { response: { id } }) +
        event("response.output_item.done", { output_index: 0, item }) +
        event("response.completed", { response: { id, usage } }),
    );
  });
  await new Promise((resolve) => server.listen(0, "127.0.0.1", resolve));
  return { requests, url: `http://127.0.0.1:${server.address().port}/v1`, close: () => server.close() };
}

async function checkCodex(options) {
  const configuration = path.join(options.temporary, "codex-home", ".codex");
  const { run } = createClient("codex", options, { CODEX_HOME: configuration });
  const model = await startResponsesModel();
  mkdirSync(configuration);
  writeFileSync(
    path.join(configuration, "config.toml"),
    `model = "stand-in"
model_provider = "local"
approval_policy = "never"
sandbox_mode = "danger-full-access"
# Otherwise Codex waits only one second for the tools of the plugin.
mcp_optional_startup_grace_ms = 0

[model_providers.local]
name = "local"
base_url = "${model.url}"
wire_api = "responses"

[analytics]
enabled = false
`,
  );

  try {
    await run("plugin", "marketplace", "add", ...options.sources.codex);
    await run("plugin", "add", "foundry-media@foundry-media");
    const output = await run("exec", "--skip-git-repo-check", "test");
    const [first, second] = model.requests;
    assert.equal(first?.tools.length, 8, `Codex has ${first?.tools.length} tools of the plugin.\n${output}`);
    assertSkills(first.body);
    assert.match(JSON.stringify(second.last), options.answer ?? missingSetting);
    await run("plugin", "remove", "foundry-media@foundry-media");
  } finally {
    model.close();
  }
}

async function checkGemini(options) {
  const { run } = createClient("gemini", options, {
    GEMINI_API_KEY: "not-used",
    GEMINI_CLI_TRUST_WORKSPACE: "true",
    GEMINI_TELEMETRY_ENABLED: "false",
  });
  await run("extensions", "install", ...options.sources.gemini, "--consent");
  assertSkills(await run("skills", "list"));
  assert.match(await run("mcp", "list"), /foundry-media .*start-server.* Connected/);
  await run("extensions", "uninstall", "foundry-media");
}

/**
 * @param sources For claude, codex, and gemini, the arguments that tell the client where the plugin is.
 * @param answer Expected answer of a tool without settings.
 * @param environment Environment variables for all clients.
 * @param folders Folders to put before PATH.
 */
export async function checkOtherClients(options) {
  assert.ok(existsSync(modules), "Run 'npm ci --prefix .github/tools/other-clients --ignore-scripts' first.");

  const failures = [];
  for (const [name, check] of [["Claude Code", checkClaudeCode], ["Codex", checkCodex], ["Gemini CLI", checkGemini]]) {
    try {
      await check(options);
      console.log(`Passed: plugin in ${name}`);
    } catch (error) {
      console.error(`Failed: plugin in ${name}\n${error.stack}`);
      failures.push(name);
    }
  }
  assert.deepEqual(failures, [], "The plugin does not work in these clients");
}
