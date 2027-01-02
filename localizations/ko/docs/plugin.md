# 에이전트 플러그인

플러그인을 설치하면 도구 8개를 제공하는 MCP 서버와 [스킬](skills.md) 2개를 AI 에이전트에 한 번에 추가할 수 있습니다. 이 플러그인은 [Agent Plugins](https://agent-plugins.org/) 형식을 따릅니다.

## 사전 준비

- [.NET SDK 10+](https://dotnet.microsoft.com/download), [Node.js 22+](https://nodejs.org/), [설치한 실행 파일](../README.md#2-서버-실행-방법-선택) 중 하나
- 사용할 도구에 필요한 Azure 리소스. [빠른 시작](../README.md#1-azure-리소스-프로비저닝)을 참고하십시오.

## 설치

이미 서버를 등록했거나 스킬을 설치했다면 먼저 [기존 설치를 정리](#기존-설치-정리)하십시오.

GitHub Copilot CLI에서 이 저장소를 플러그인 마켓플레이스로 추가한 뒤 플러그인을 설치합니다.

```bash
copilot plugin marketplace add justinyoo/foundry-media-mcp-server
copilot plugin install foundry-media@foundry-media
```

아직 설정을 저장하지 않았다면 터미널에서 `init`을 실행합니다. `init`은 엔드포인트 등의 설정을 입력받아 모든 설치 방법이 함께 사용하는 `~/.foundry-media/.env`에 저장합니다. 이때 서버도 다운로드하므로 첫 세션이 더 빨리 시작됩니다. 자세한 내용은 [설정 초기화](../README.md#3-설정-초기화)를 참고하십시오.

```bash
# .NET SDK
dnx foundry-media --prerelease --yes init

# Node.js
npx -y foundry-media init
```

그런 다음 새 세션을 시작합니다. 설치 결과는 터미널에서 `copilot mcp get foundry-media`와 `copilot skill list`로 확인합니다.

### 다른 클라이언트

저장소에는 다음 클라이언트용 플러그인 파일도 들어 있습니다.

| 클라이언트 | 설치 | 확인한 범위 |
|---|---|---|
| [Claude Code](https://code.claude.com/docs/en/discover-plugins) | `claude plugin marketplace add justinyoo/foundry-media-mcp-server`<br>`claude plugin install foundry-media@foundry-media` | 2.1.358 버전: 설치, 스킬, 서버 연결 |
| [Codex](https://developers.openai.com/codex/plugins/build) | `codex plugin marketplace add justinyoo/foundry-media-mcp-server`<br>`codex plugin add foundry-media@foundry-media` | 0.180.0 버전: 설치, 스킬, 도구 호출 |
| [Gemini CLI](https://geminicli.com/docs/extensions/) | `gemini extensions install https://github.com/justinyoo/foundry-media-mcp-server --ref main` | 0.74.1 버전: 설치, 스킬, 서버 연결 |
| [Cursor](https://cursor.com/docs/plugins) | 대시보드에서 저장소를 팀 마켓플레이스로 가져옵니다. 그런 다음 **Customize**에서 **foundry-media**를 설치합니다. | 확인하지 않음 |

Gemini CLI에는 `--ref main`이 필요합니다. 이 옵션이 없으면 Gemini CLI가 최신 릴리스의 파일을 설치하는데, 그 파일은 아직 이전 버전의 서버를 가리킵니다. Gemini CLI가 대신 `git clone`으로 설치할지 물으면 동의하십시오.

CI는 x64와 ARM64 기반의 Windows, macOS, Linux에서 Claude Code, Codex, Gemini CLI로 플러그인을 확인합니다. 이때 플러그인의 로컬 복사본을 사용하며 실제 모델은 사용하지 않습니다. GitHub에서 설치하는 것은 macOS ARM64에서만 확인했습니다. Agent Plugins를 지원하는 다른 클라이언트에서도 동작할 수 있지만 확인하지 않았습니다.

## 서버 시작 방식

플러그인 버전마다 사용할 서버 버전이 정해져 있습니다. 플러그인은 다음 표에서 조건에 맞는 첫 번째 방법으로 서버를 시작합니다.

| 순서 | 방법 | 조건 |
|---|---|---|
| 1 | 설치한 실행 파일 | 플러그인과 버전이 같습니다. 플러그인은 `PATH`, `~/.dotnet/tools`, `~/.foundry-media/bin` 순서로 `foundry-media`를 찾습니다. |
| 2 | `dnx` | .NET SDK 10+가 설치되어 있습니다. |
| 3 | `npx` | Node.js가 설치되어 있습니다. |
| 4 | 설치한 실행 파일(다른 버전) | `dnx`와 `npx`를 모두 사용할 수 없습니다. |

- **다운로드 없이 시작**: `dnx`와 `npx`는 새 버전을 처음 시작할 때 약 10MB를 다운로드합니다. 이 다운로드를 피하려면 플러그인과 같은 버전의 서버를 미리 설치합니다. `npm install --global foundry-media@<version>` 또는 `dotnet tool install --global foundry-media --version <version>`을 실행하십시오. 플러그인의 버전은 `copilot plugin list`로 확인합니다.
- **차단된 레지스트리**: 선택한 방법이 실패해도 플러그인은 다음 방법을 시도하지 않습니다. 예를 들어 회사의 NuGet 피드에 패키지가 없으면 `dnx`가 실패합니다. 이 문제도 플러그인과 같은 버전의 서버를 설치하면 해결됩니다.
- **직접 빌드한 서버**: 다른 버전이나 직접 빌드한 실행 파일을 사용하려면 플러그인 대신 [서버를 직접 등록](copilot-setup.md#github-copilot-cli에-등록)하십시오.

도구가 보이지 않으면 클라이언트 로그에서 서버에 필요한 것이 무엇인지 확인하십시오. GitHub Copilot CLI는 로그를 `~/.copilot/logs`에 저장합니다.

## 업데이트

```bash
copilot plugin update foundry-media
```

이 명령은 스킬과 함께 `dnx`나 `npx`로 시작하는 서버의 버전도 업데이트합니다. 업데이트한 뒤에는 새 세션을 시작하십시오. 실행 파일을 직접 설치했다면 실행 파일도 새 버전으로 설치합니다.

다른 클라이언트에서는 `claude plugin update foundry-media@foundry-media`, `codex plugin marketplace upgrade foundry-media`, `gemini extensions update foundry-media`를 사용합니다.

## 제거

```bash
copilot plugin uninstall foundry-media
copilot plugin marketplace remove foundry-media
```

다른 클라이언트에서는 `claude plugin uninstall foundry-media@foundry-media`, `codex plugin remove foundry-media@foundry-media`, `gemini extensions uninstall foundry-media`를 사용합니다.

`~/.foundry-media`의 설정과 `~/foundry-media`의 파일은 그대로 남습니다.

## 기존 설치 정리

GitHub Copilot CLI에서는 기존 설치를 제거하지 않아도 플러그인을 설치할 수 있습니다. 하지만 그러면 Copilot CLI는 두 서버 중 하나만 사용하며, 같은 스킬도 하나만 사용합니다.

- **MCP 서버**: `~/.copilot/mcp-config.json`에 등록한 `foundry-media`보다 플러그인이 우선하며, 등록할 때 지정한 환경 변수와 타임아웃도 적용되지 않습니다. 환경 변수를 지정했다면 먼저 `~/.foundry-media/.env`에 저장하십시오. 대부분은 `init`에서 입력할 수 있지만, `FAL_*_DEPLOYMENT` 설정은 파일에 직접 추가해야 합니다. 그런 다음 `copilot mcp remove foundry-media`를 실행합니다.
- **스킬**: 직접 설치한 스킬이 플러그인의 스킬보다 우선하며, `copilot plugin update`로 업데이트되지 않습니다. 플러그인의 스킬을 사용하려면 직접 설치한 스킬을 [제거](skills.md#제거)하십시오.
