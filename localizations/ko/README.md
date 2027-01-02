# Foundry 미디어 MCP 서버

[English](../../README.md) | 한국어

[![npm version](https://img.shields.io/npm/v/foundry-media?logo=npm&label=npm)](https://www.npmjs.com/package/foundry-media)
[![npm downloads](https://img.shields.io/npm/d18m/foundry-media?logo=npm&label=npm%20downloads)](https://www.npmjs.com/package/foundry-media)
[![NuGet version](https://img.shields.io/nuget/v/foundry-media?logo=nuget&label=NuGet)](https://www.nuget.org/packages/foundry-media)
[![NuGet downloads](https://img.shields.io/nuget/dt/foundry-media?logo=nuget&label=NuGet%20downloads)](https://www.nuget.org/packages/foundry-media)
[![MCP Registry version](https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fregistry.modelcontextprotocol.io%2Fv0.1%2Fservers%2Fio.github.justinyoo%252Ffoundry-media-mcp-server%2Fversions%2Flatest&query=%24.server.version&prefix=v&logo=modelcontextprotocol&label=MCP%20Registry)](https://registry.modelcontextprotocol.io/?q=io.github.justinyoo%2Ffoundry-media-mcp-server)
[![GitHub stars](https://img.shields.io/github/stars/justinyoo/foundry-media-mcp-server?style=flat&logo=github&label=GitHub%20stars)](https://github.com/justinyoo/foundry-media-mcp-server)
[![GitHub Sponsors](https://img.shields.io/badge/GitHub%20Sponsors-Sponsor-ea4aaa?logo=githubsponsors&logoColor=white)](https://github.com/sponsors/justinyoo)

Microsoft Foundry의 MAI 이미지 모델과 fal 동영상 모델, Azure Speech를 사용하는 로컬 stdio MCP 서버입니다. 별도의 스킬 없이 이미지를 생성하거나 편집하고, 동영상을 생성하고, 음성을 합성하거나 전사하며, 사용 가능한 음성 목록을 조회할 수 있습니다.

## 사전 준비

- [Microsoft Foundry](https://learn.microsoft.com/azure/foundry/) 접근용 [Azure 구독](https://azure.microsoft.com/pricing/purchase-options/azure-account)
- [Azure Developer CLI](https://learn.microsoft.com/azure/developer/azure-developer-cli/)
- [Azure CLI](https://learn.microsoft.com/cli/azure/)
- [서버 실행 방법](#2-서버-실행-방법-선택)에 따라 [Node.js 22+](https://nodejs.org/), [.NET SDK 10+](https://dotnet.microsoft.com/download), [GitHub CLI](https://cli.github.com/) 중 하나

서버는 x64와 ARM64 기반의 Windows, macOS, Linux에서 실행됩니다. Linux에서는 Ubuntu 22.04나 Debian 12처럼 glibc 2.34 이상을 포함한 배포판과 OpenSSL이 필요합니다. `node:24-bookworm-slim`처럼 작은 컨테이너 이미지에는 OpenSSL과 CA 인증서가 없으므로 `openssl`과 `ca-certificates` 패키지를 설치하십시오.

## 빠른 시작

### 1. Azure 리소스 프로비저닝

`azd`로 Microsoft Foundry 리소스(`MAI-Image-2.7` 배포 및 Azure Speech 포함)를 프로비저닝합니다.

```bash
azd auth login
azd init --template justinyoo/foundry-media-mcp-server --up
```

이 명령은 `foundry-media-mcp-server` 폴더를 만들며, 이 폴더는 3단계에서 다시 사용합니다.

#### 선택 사항: 동영상 모델 추가

동영상 도구에는 fal 모델이 필요하며, 기본적으로는 배포하지 않습니다. 사용하려면 먼저 다음을 준비하십시오.

- **`Fal.EnableDeploy` 등록**: Azure 구독의 프리뷰 기능입니다. 구독의 Owner 또는 Contributor 역할이 필요하며 최대 30분이 걸릴 수 있습니다. Microsoft는 fal 모델을 배포하기 전에 이 기능을 등록하도록 요구합니다.
- **[fal 서비스 약관](https://fal.ai/legal) 검토**: 모델을 배포하면 조직을 대신해 약관에 동의하게 되며, 프롬프트와 이미지가 Microsoft 외부의 fal로 전송됩니다.

```bash
az feature register --namespace Microsoft.CognitiveServices --name Fal.EnableDeploy
az feature show --namespace Microsoft.CognitiveServices --name Fal.EnableDeploy --query properties.state
```

상태가 `Registered`로 바뀌면 모델을 배포합니다.

```bash
cd foundry-media-mcp-server
azd env set DEPLOY_FAL_VIDEO true
azd up
```

자세한 내용은 [fal 동영상 모델 배포](docs/configuration.md#fal-동영상-모델-배포)를 참고하십시오.

### 2. 서버 실행 방법 선택

GitHub Copilot CLI에서는 [플러그인](docs/plugin.md)이 가장 간편합니다. 서버를 등록해 .NET SDK나 Node.js로 시작하고, [스킬](#스킬)도 함께 설치합니다. 이미 서버를 등록했거나 스킬을 설치했다면 먼저 [기존 설치를 정리](docs/plugin.md#기존-설치-정리)하십시오. 그런 다음 플러그인을 설치합니다.

```bash
copilot plugin marketplace add justinyoo/foundry-media-mcp-server
copilot plugin install foundry-media@foundry-media
```

설치한 뒤에는 [설정을 저장](#3-설정-초기화)하고 4단계는 건너뜁니다. 이 플러그인은 [Claude Code, Codex 등 다른 클라이언트](docs/plugin.md#다른-클라이언트)에서도 사용할 수 있습니다.

GitHub Copilot CLI나 다른 MCP 클라이언트에 서버를 직접 등록하려면 아래 방법 중 하나를 선택합니다.

세 가지 방법 모두 같은 네이티브 실행 파일을 실행하고 `~/.foundry-media/.env`의 설정을 함께 사용하므로, 언제든지 다른 방법으로 바꿀 수 있습니다.

| 방법 | 필요한 도구 | 명령 |
|---|---|---|
| [npm 패키지](https://www.npmjs.com/package/foundry-media) | Node.js 22+ | `npx -y foundry-media` |
| [NuGet 패키지](https://www.nuget.org/packages/foundry-media) | .NET SDK 10+ | `dnx foundry-media --prerelease --yes --verbosity quiet` |
| 설치한 실행 파일 | GitHub CLI | `~/.foundry-media/bin/foundry-media` |

`npx`와 `dnx`는 처음 실행할 때 서버를 다운로드하므로 바로 3단계로 넘어가면 됩니다. 프리뷰 버전만 있는 동안에는 `dnx`에 `--prerelease`가 필요합니다.

실행 파일을 설치해 사용하려면 아래 스크립트를 실행합니다. 최신 릴리스를 `$HOME/.foundry-media/bin`에 설치합니다.

```powershell
# Windows
& { irm 'https://raw.githubusercontent.com/justinyoo/foundry-media-mcp-server/main/scripts/install.ps1' | iex }
```

```bash
# macOS/Linux
curl -fsSL https://raw.githubusercontent.com/justinyoo/foundry-media-mcp-server/main/scripts/install.sh | bash
```

### 3. 설정 초기화

`azd`가 만든 폴더에서 초기 설정을 진행합니다. `init`이 `azd` 환경의 엔드포인트를 읽어 기본값으로 보여 주므로, 각 값은 Enter를 눌러 그대로 쓰거나 다른 값을 입력해 바꿀 수 있습니다. API 키 인증(`apikey`, 기본값) 또는 비밀번호 없는 Microsoft Entra ID 인증(`entra`)을 선택할 수 있습니다. 설정은 `~/.foundry-media/.env`에 저장되며 서버도 이 파일을 읽습니다. 이 명령은 MCP 서버를 시작하거나 Azure API를 호출하지 않습니다.

```bash
cd foundry-media-mcp-server
```

그런 다음 선택한 방법에 맞는 명령을 실행합니다.

```bash
# npm 패키지
npx -y foundry-media init

# NuGet 패키지
dnx foundry-media --prerelease --yes init

# 설치한 실행 파일(macOS/Linux)
"$HOME/.foundry-media/bin/foundry-media" init
```

```powershell
# 설치한 실행 파일(Windows)
& "$HOME/.foundry-media/bin/foundry-media.exe" init
```

기본 설정에서는 `init`이 폴더도 두 개 만듭니다. 사용할 이미지와 오디오는 `~/foundry-media/input`에 넣고, 결과물은 `~/foundry-media/output`에서 확인하십시오.

전체 환경 변수, Microsoft Entra ID RBAC 사전 요구 사항, `.env` 탐색 규칙 및 수동 설정 방법은 [구성](docs/configuration.md)을 참고하십시오.

### 4. GitHub Copilot CLI에 등록

플러그인을 설치했다면 이 단계를 건너뜁니다.

`~/.copilot/mcp-config.json`에 서버를 추가하거나 `/mcp add`를 실행합니다. npm 패키지를 사용할 때는 다음과 같이 설정합니다.

```json
{
  "mcpServers": {
    "foundry-media": {
      "type": "local",
      "command": "npx",
      "args": ["-y", "foundry-media"],
      "tools": ["*"]
    }
  }
}
```

NuGet 패키지를 사용할 때는 다음 값으로 바꿉니다.

```json
"command": "dnx",
"args": ["foundry-media", "--prerelease", "--yes", "--verbosity", "quiet"],
```

설치한 실행 파일 등록, 버전 고정, 소스에서 실행(`dotnet run`), 로컬 직접 게시 및 클라이언트 타임아웃 설정은 [Copilot 설정](docs/copilot-setup.md)을 참고하십시오.

## 도구

| 도구 | 용도 |
|---|---|
| `generate_image` | 프롬프트로 PNG 이미지를 생성합니다. |
| `edit_image` | PNG 또는 JPEG 이미지 1~5개를 편집하거나 조합해 PNG로 저장합니다. |
| `generate_video` | 텍스트나 이미지로 동영상 생성 작업을 시작하고 작업 ID를 반환합니다. |
| `get_video_status` | 동영상 작업의 상태를 조회합니다. |
| `download_video` | 완료된 동영상 작업의 MP4를 저장합니다. |
| `text_to_speech` | 텍스트를 MP3 또는 WAV 오디오 파일로 합성합니다. |
| `list_voices` | 특정 로케일(Locale)에서 사용할 수 있는 Azure Speech 음성 목록을 조회합니다. |
| `speech_to_text` | 빠른 전사(Fast Transcription) API로 로컬 오디오 파일을 전사합니다. |

동영상 도구는 [동영상 모델을 추가](#선택-사항-동영상-모델-추가)한 뒤에만 사용할 수 있으며, 이를 위해 Azure 구독에 `Fal.EnableDeploy`를 등록해야 합니다.

기본값, 지원 형식과 제한 사항, 파일 경로 제한 및 재시도 정책은 [도구와 동작](docs/tools.md)을 참고하십시오.

## 스킬

도구는 스킬 없이도 동작합니다. 사용하는 AI 에이전트가 [에이전트 스킬(Agent Skills)](https://agentskills.io/)을 지원한다면 다음 스킬을 선택해 설치할 수 있습니다. 여러 도구가 필요한 작업을 에이전트가 끝까지 진행하도록 안내합니다.

| 스킬 | 용도 |
|---|---|
| [`foundry-media-generate`](skills/foundry-media-generate/README.md) | 이미지를 다듬고 동영상으로 만들며, 오디오를 전사하거나 내레이션을 만듭니다. 과금되는 동영상 작업은 먼저 승인을 받습니다. |
| [`foundry-media-setup`](skills/foundry-media-setup/README.md) | 서버를 설치하고 등록하며, 설정 누락, 폴더 오류, 인증 및 권한 오류를 해결합니다. |

[플러그인](docs/plugin.md)에는 두 스킬이 모두 들어 있습니다. 스킬만 따로 설치하는 방법과 사용, 업데이트 및 제거 방법은 [에이전트 스킬](docs/skills.md)을 참고하십시오.

## 문서

- [구성](docs/configuration.md): 환경 변수, `.env` 탐색 순서, `init` 동작 및 보안 안내
- [에이전트 플러그인](docs/plugin.md): 플러그인의 설치, 업데이트, 제거 및 서버 시작 방식
- [Copilot 설정](docs/copilot-setup.md): 설치 방법별 Copilot CLI 등록, 소스에서 빌드 및 게시, 타임아웃 설정
- [도구와 동작](docs/tools.md): 도구 상세 사양, 파일 및 오류 처리, 검증 상태 및 API 참고 자료
- [에이전트 스킬](docs/skills.md): 선택 사항인 스킬의 설치, 사용, 업데이트 및 제거

## 기여

개발 환경, 테스트, CI 및 릴리스 절차는 [기여 안내](../../CONTRIBUTING.md)를 참고하십시오.
