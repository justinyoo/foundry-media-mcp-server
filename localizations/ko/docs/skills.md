# 에이전트 스킬

MCP 서버는 스킬 없이도 동작합니다. 여기서 소개하는 [에이전트 스킬(Agent Skills)](https://agentskills.io/)은 선택 사항입니다. AI 에이전트에게 여러 도구를 함께 쓰는 방법, 사용자에게 승인을 받아야 하는 시점, 오류가 났을 때 대처하는 방법을 알려 줍니다.

| 스킬 | 용도 | 필요하지 않은 경우 |
|---|---|---|
| [`foundry-media-generate`](../skills/foundry-media-generate/README.md) | 이미지 다듬기, 이미지나 스토리보드로 동영상 만들기, 오디오 전사와 내레이션 | 이미지 한 장, 음성 목록, 전사 한 번으로 끝나는 작업 |
| [`foundry-media-setup`](../skills/foundry-media-setup/README.md) | 서버 설치와 등록 및 설정, 설정 누락과 폴더 오류, 인증 및 권한 오류 해결 | 이미 잘 동작하는 서버 |

`foundry-media-generate`는 동영상 작업을 시작하기 전에 승인을 요청합니다. 모든 클립의 모델, 길이, 해상도를 보여 주므로 목록 전체를 한 번에 승인하면 됩니다. 설정 변경, 클립 추가, 재시도는 다시 승인을 받습니다.

`foundry-media-setup`은 사용자가 명령을 승인한 뒤에만 서버를 설치하고 등록합니다. API 키는 요청하지 않습니다. 키는 사용자가 자신의 터미널에서 `init`에 직접 입력합니다.

## 설치

[플러그인](plugin.md)을 설치하면 두 스킬과 MCP 서버가 함께 설치됩니다. 이 플러그인 없이 스킬만 설치하려면 아래 내용을 따르십시오.

스킬은 MCP 서버의 도구를 사용합니다. [Copilot 설정](copilot-setup.md#github-copilot-cli에-등록)을 보고 서버를 직접 등록하거나, 스킬을 먼저 설치한 뒤 `foundry-media-setup`으로 에이전트에게 맡길 수 있습니다.

아래 방법 중 하나만 선택합니다. 여러 방법을 함께 사용하면 같은 스킬이 중복으로 설치됩니다.

### 스킬 CLI

GitHub Copilot을 비롯한 [여러 에이전트](https://github.com/vercel-labs/skills#supported-agents)에서 사용할 수 있으며, [Node.js](https://nodejs.org/)가 필요합니다. 스킬을 사용할 프로젝트에서 실행합니다.

```bash
npx skills add justinyoo/foundry-media-mcp-server --skill '*' --agent github-copilot
```

- 모든 프로젝트에서 사용하려면 `--global`을 추가합니다.
- 스킬을 하나만 설치하려면 `'*'`를 스킬 이름으로 바꿉니다.
- 다른 에이전트에 설치하려면 `--agent` 값을 바꿉니다.

### GitHub Copilot CLI

Node.js가 없어도 됩니다. 각 스킬은 파일 하나로 되어 있어 URL로 추가할 수 있습니다.

```bash
copilot skill add https://raw.githubusercontent.com/justinyoo/foundry-media-mcp-server/main/skills/foundry-media-generate/SKILL.md
copilot skill add https://raw.githubusercontent.com/justinyoo/foundry-media-mcp-server/main/skills/foundry-media-setup/SKILL.md
```

스킬은 `~/.copilot/skills`에 저장되며 모든 프로젝트에 적용됩니다. 현재 프로젝트의 `.github/skills`에 저장하려면 `--project`를 추가합니다.

### 스킬 하나만 플러그인으로 설치

GitHub Copilot CLI에서는 스킬을 각각 별도의 플러그인으로도 설치할 수 있으며, 나중에 명령 하나로 업데이트할 수 있습니다. 예를 들어 `foundry-media-generate`는 다음과 같이 설치합니다.

```bash
copilot plugin marketplace add justinyoo/foundry-media-mcp-server
copilot plugin install foundry-media-generate@foundry-media
```

다른 스킬은 `foundry-media-setup@foundry-media`로 설치합니다. 두 플러그인에는 각각 해당 스킬만 들어 있으므로 MCP 서버는 직접 등록해야 합니다. `foundry-media` 플러그인과는 함께 설치하지 마십시오. 그 플러그인에는 이미 두 스킬이 모두 들어 있어 같은 스킬이 두 번 나타납니다.

## 사용

새 세션을 시작하고, 터미널에서 `copilot skill list`를 실행해 스킬이 보이는지 확인합니다. 요청이 스킬의 용도와 맞으면 에이전트가 알아서 스킬을 선택합니다. 스킬 이름을 직접 지정할 수도 있습니다.

```text
/foundry-media-generate 이 스토리보드로 9:16 제품 티저 클립 세 개를 만들어 줘.
```

```text
/foundry-media-generate meeting.mp3를 전사하고 짧은 영어 요약을 내레이션으로 만들어 줘.
```

```text
/foundry-media-setup 서버를 설치하고 Copilot CLI에 등록해 줘.
```

```text
/foundry-media-setup generate_image에서 FOUNDRY_ENDPOINT가 설정되지 않았다고 나와.
```

## 업데이트

스킬 CLI로 설치한 경우:

```bash
npx skills update foundry-media-generate foundry-media-setup
```

GitHub Copilot CLI로 설치한 경우에는 스킬을 [제거](#제거)한 뒤 다시 추가합니다.

플러그인으로 설치한 경우에는 `copilot plugin update`에 플러그인 이름을 지정합니다.

```bash
copilot plugin update foundry-media-generate
```

## 제거

스킬 CLI로 설치한 경우:

```bash
npx skills remove foundry-media-generate foundry-media-setup
```

GitHub Copilot CLI로 설치한 경우:

```bash
copilot skill remove foundry-media-generate
copilot skill remove foundry-media-setup
```

플러그인으로 설치한 경우에는 `copilot plugin uninstall`에 플러그인 이름을 지정합니다.

```bash
copilot plugin uninstall foundry-media-generate
```

스킬을 제거해도 MCP 서버와 설정에는 영향이 없습니다.
