# Foundry 미디어 MCP 서버

[English](../../README.md) | 한국어

Microsoft Foundry의 MAI 이미지 모델과 fal 동영상 모델, Azure Speech를 사용하는 로컬 stdio MCP 서버입니다. 별도의 스킬 없이 이미지를 생성하거나 편집하고, 동영상을 생성하고, 음성을 합성하거나 전사하며, 사용 가능한 음성 목록을 조회할 수 있습니다.

## 사전 준비

- [.NET SDK 11+](https://dotnet.microsoft.com/download/dotnet/11.0)
- [Microsoft Foundry](https://learn.microsoft.com/azure/foundry/) 접근용 [Azure 구독](https://azure.microsoft.com/pricing/purchase-options/azure-account)
- [Azure Developer CLI](https://learn.microsoft.com/azure/developer/azure-developer-cli/)
- [Azure CLI](https://learn.microsoft.com/cli/azure/)
- [GitHub CLI](https://cli.github.com/)

## 빠른 시작

### 1. Azure 리소스 프로비저닝

`azd`로 Microsoft Foundry 리소스(`MAI-Image-2.7` 배포 및 Azure Speech 포함)를 프로비저닝합니다.

```bash
azd auth login
azd init --template justinyoo/foundry-media-mcp-server --up
```

### 2. 최신 릴리스 설치

아래 스크립트를 실행하여 최신 릴리스의 `fmmcp` 명령을 `$HOME/.fmmcp/bin`에 설치합니다.

```powershell
# Windows
& { irm 'https://raw.githubusercontent.com/justinyoo/foundry-media-mcp-server/main/scripts/install.ps1' | iex }
```

```bash
# macOS/Linux
curl -fsSL https://raw.githubusercontent.com/justinyoo/foundry-media-mcp-server/main/scripts/install.sh | bash
```

### 3. 설정 초기화

`azd`가 만든 폴더에서 초기 설정을 진행합니다. `init`이 `azd` 환경의 엔드포인트를 읽어 기본값으로 보여 주므로, 각 값은 Enter를 눌러 그대로 쓰거나 다른 값을 입력해 바꿀 수 있습니다. API 키 인증(`apikey`, 기본값) 또는 비밀번호 없는 Microsoft Entra ID 인증(`entra`)을 선택할 수 있습니다. 설정은 `~/.fmmcp/.env`에 저장되며 서버도 이 파일을 읽습니다. 이 명령은 MCP 서버를 시작하거나 Azure API를 호출하지 않습니다.

```powershell
# Windows
cd foundry-media-mcp-server
& "$HOME/.fmmcp/bin/fmmcp.exe" init
```

```bash
# macOS/Linux
cd foundry-media-mcp-server
"$HOME/.fmmcp/bin/fmmcp" init
```

전체 환경 변수, Microsoft Entra ID RBAC 사전 요구 사항, `.env` 탐색 규칙 및 수동 설정 방법은 [구성](docs/configuration.md)을 참고하십시오.

### 4. GitHub Copilot CLI에 등록

`~/.copilot/mcp-config.json`에 서버를 추가하거나 `/mcp add`를 실행합니다. 아래 설정의 `/path/to/home`을 홈 디렉터리의 전체 경로로 바꾸어 입력합니다(Windows에서는 `.exe`를 붙입니다).

```json
{
  "mcpServers": {
    "foundry-media": {
      "type": "local",
      "command": "/path/to/home/.fmmcp/bin/fmmcp",
      "args": [],
      "tools": ["*"]
    }
  }
}
```

소스에서 실행(`dotnet run`), 로컬 직접 게시 및 클라이언트 타임아웃 설정은 [Copilot 설정](docs/copilot-setup.md)을 참고하십시오.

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

동영상 도구를 사용하려면 fal 모델 배포가 필요하며, `azd`에서는 [옵션을 켠 경우](docs/configuration.md#fal-동영상-모델-배포)에만 만듭니다. 데이터가 Microsoft 외부의 fal로 전송된다는 점을 비롯한 사전 준비 사항은 [동영상 API](docs/configuration.md#동영상-api)를 참고하십시오.

기본값, 지원 형식과 제한 사항, 파일 경로 제한 및 재시도 정책은 [도구와 동작](docs/tools.md)을 참고하십시오.

## 문서

- [구성](docs/configuration.md): 환경 변수, `.env` 탐색 순서, `init` 동작 및 보안 안내
- [Copilot 설정](docs/copilot-setup.md): 소스에서 빌드 및 게시, Copilot CLI 등록 및 타임아웃 설정
- [도구와 동작](docs/tools.md): 도구 상세 사양, 파일 및 오류 처리, 검증 상태 및 API 참고 자료

## 기여

개발 환경, 테스트, CI 및 릴리스 절차는 [기여 안내](../../CONTRIBUTING.md)를 참고하십시오.
