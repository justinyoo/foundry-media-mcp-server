# Foundry 미디어 MCP 서버

Microsoft Foundry의 MAI 이미지 모델과 Azure Speech를 사용하는 로컬 stdio MCP 서버입니다. 별도의 스킬 없이 이미지를 생성하거나 편집하고, 음성을 합성하거나 전사할 수 있습니다. 음성 목록 조회도 지원합니다.

## 준비

- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0)
- [Microsoft Foundry](https://learn.microsoft.com/azure/foundry/openai/how-to/model-router): 엔드포인트와 API 키
- [GitHub CLI](https://cli.github.com/)
- OS별 네이티브 컴파일 도구: [Native AOT 게시 안내](CONTRIBUTING.md#native-aot-게시) 참조

## 환경 변수

| 변수 | 설명 |
|---|---|
| `FOUNDRY_ENDPOINT` | 이미지 API 엔드포인트. 예: `https://<resource>.services.ai.azure.com` |
| `FOUNDRY_API_KEY` | 이미지 API 키. `SPEECH_KEY`가 없을 때 음성 API에도 사용 |
| `MAI_IMAGE_DEPLOYMENT` | 이미지 모델 배포 이름. 기본값 `MAI-Image-2.7` |
| `SPEECH_ENDPOINT` | Speech 리소스 엔드포인트. 예: `https://<resource>.cognitiveservices.azure.com` |
| `SPEECH_REGION` | `SPEECH_ENDPOINT`가 없을 때 사용하는 Azure 지역. 예: `koreacentral` |
| `SPEECH_KEY` | Speech API 키. 없으면 `FOUNDRY_API_KEY` 사용 |
| `OUTPUT_DIR` | 결과 폴더의 절대 경로. 기본값은 사용자 홈 아래의 `foundry-media-mcp-output` |
| `INPUT_ROOT` | 입력 파일을 추가로 읽을 수 있는 폴더의 절대 경로. 선택 사항 |
| `FOUNDRY_MEDIA_MCP_ENV_FILE` | 읽을 `.env` 파일의 절대 경로. 설정하면 기본 위치를 찾지 않습니다. 선택 사항 |

### `.env` 파일

서버는 시작할 때 `.env` 파일을 한 번 읽고, 프로세스 환경 변수에 없거나 값이 비어 있는 항목을 채웁니다. 프로세스 환경 변수에 값이 있으면 `.env`의 값보다 우선합니다. 다음 순서로 파일을 찾아 처음 발견한 파일 하나만 읽습니다.

1. `FOUNDRY_MEDIA_MCP_ENV_FILE`에 지정한 파일
2. 실행 파일과 같은 폴더의 `.env`. 게시한 실행 파일은 이 위치를 사용합니다.
3. 소스에서 빌드하거나 `dotnet run`으로 실행할 때는 `src/FoundryMediaMcp/.env`

`FOUNDRY_MEDIA_MCP_ENV_FILE`에 지정한 파일이 없으면 표준 오류에 경고를 남기고 `.env` 값 없이 시작합니다. 값 안의 `${VAR}`는 확장하지 않고 그대로 사용합니다.

`foundry-media-mcp init`을 실행하면 터미널에서 설정을 입력하고 `.env`를 만들거나 수정할 수 있습니다. 실행 예시는 아래 [설치와 실행](#설치와-실행)을 참고하세요. 수동으로 설정하려면 [`.env.example`](src/FoundryMediaMcp/.env.example)을 프로젝트 폴더 또는 게시된 실행 파일 폴더에 `.env`로 복사한 뒤 필요한 값을 입력하세요.

`init`은 위 순서로 발견한 기존 파일을 수정합니다. 파일이 없으면 게시 바이너리는 실행 파일 폴더에, 소스 빌드와 `dotnet run`은 프로젝트 폴더에 생성합니다. `FOUNDRY_MEDIA_MCP_ENV_FILE`이 설정되어 있으면 파일이 아직 없어도 지정한 절대 경로에 저장하며, 부모 폴더는 미리 만들어 두어야 합니다.

각 프롬프트에는 `(Enter: keep, !clear: clear)`가 표시됩니다. Enter로 기존 값을 유지하고 `!clear`로 비울 수 있습니다. 이미지와 음성 중 필요한 항목만 설정해도 됩니다. 키는 기존 값과 새 입력 모두 화면에 표시하지 않으며, 프로세스 환경 변수의 값을 파일에 복사하지 않습니다. 마지막 저장 확인에 `y` 또는 `yes`를 입력해야 반영됩니다. 기본 응답은 저장하지 않음이며 Escape, Ctrl+C 또는 입력 종료로 취소할 수 있습니다.

`init`은 실제 터미널에서만 실행할 수 있으며 파이프와 입력·출력 리디렉션을 지원하지 않습니다. 기존 주석과 다른 변수는 유지하지만 여러 줄 값, `export` 등 지원하지 않는 구문은 수정하지 않고 오류를 반환합니다. 새 값은 줄바꿈·제어문자를 포함하거나 서버에서 같은 값으로 다시 읽을 수 없는 경우 재입력해야 합니다. 서버가 값을 다듬어 읽으므로 앞뒤 공백이 있는 값도 입력할 수 없습니다.

저장 시 같은 폴더의 임시 파일을 거쳐 교체하며 Linux/macOS에서는 임시 파일과 최종 파일의 권한을 600으로 제한합니다. 심볼릭 링크나 junction을 포함하는 저장 경로는 거절합니다. 다른 프로세스가 동시에 경로를 바꿀 수 있으므로 설정 폴더의 쓰기 권한도 신뢰할 수 있는 사용자로 제한하세요.

`.env`는 `.gitignore`에 포함되어 있습니다. 키가 평문으로 저장되므로 파일 접근 권한을 제한하고 공유하지 마세요.

서버는 Foundry와 Speech 서비스에 연결할 때 HTTPS를 사용합니다. 로컬 모의 테스트에서는 루프백 주소에만 HTTP를 허용합니다.

키를 소스 코드나 공유 설정에 넣지 말고 로컬 자격 증명 보관 방법과 파일 접근 권한을 확인하세요. 서버의 기본 로그에는 키, 프롬프트, 음성 내용과 원격 오류 본문을 기록하지 않습니다.

## 설치와 실행

아래 스크립트를 실행하면 최신 릴리스 바이너리를 `$HOME/foundry-media-mcp`에 설치합니다.

```powershell
# Windows x64
& { irm 'https://raw.githubusercontent.com/justinyoo/foundry-media-mcp-server/main/scripts/install.ps1' | iex }
```

```bash
# Linux x64 / macOS ARM64
curl -fsSL https://raw.githubusercontent.com/justinyoo/foundry-media-mcp-server/main/scripts/install.sh | bash
```

설치한 실행 파일로 초기 설정을 진행하세요. 이 명령은 MCP 서버를 시작하거나 Azure API를 호출하지 않습니다.

```powershell
# Windows x64
& "$HOME/foundry-media-mcp/foundry-media-mcp.exe" init
```

```bash
# Linux x64 / macOS ARM64
"$HOME/foundry-media-mcp/foundry-media-mcp" init
```

소스에서 실행할 때는 저장소 루트에서 다음 명령을 사용하세요.

```bash
dotnet run --project src/FoundryMediaMcp/FoundryMediaMcp.csproj -- init
```

릴리스가 없거나 직접 빌드하려면 각 운영체제의 저장소 루트에서 다음 명령으로 실행 파일을 게시하세요.

```powershell
# Windows x64
dotnet publish src/FoundryMediaMcp/FoundryMediaMcp.csproj `
    -c Release -r win-x64 --self-contained true -o artifacts/publish/win-x64
```

```bash
# Linux x64
dotnet publish src/FoundryMediaMcp/FoundryMediaMcp.csproj \
    -c Release -r linux-x64 --self-contained true -o artifacts/publish/linux-x64
```

```bash
# macOS ARM64
dotnet publish src/FoundryMediaMcp/FoundryMediaMcp.csproj \
    -c Release -r osx-arm64 --self-contained true -o artifacts/publish/osx-arm64
```

게시된 실행 파일은 `artifacts/publish/<RID>/foundry-media-mcp`에 있으며, Windows에서는 `.exe` 확장자가 붙습니다.

직접 게시한 실행 파일도 `init` 인자로 설정할 수 있습니다. MCP 클라이언트에 등록할 때는 `init` 인자를 넣지 않습니다.

같은 폴더에 이전 이름의 실행 파일이 남아 있을 수 있으므로 기존 MCP 설정의 실행 경로도 새 이름으로 변경하세요. Native AOT 게시의 사전 조건과 테스트 방법은 [기여 안내](CONTRIBUTING.md#native-aot-게시)를 참고하세요.

## Copilot에 등록

GitHub Copilot CLI의 사용자 설정 `~/.copilot/mcp-config.json`을 직접 수정하거나 `/mcp add` 폼에서 서버와 환경 변수를 입력할 수 있습니다. 설정이 저장되므로 실행할 때마다 다시 입력할 필요는 없습니다.

### AOT 바이너리 등록

네이티브 바이너리를 등록할 때는 아래 설정의 `/path/to/foundry-media-mcp/foundry-media-mcp`를 실제 실행 파일 경로로 바꾸세요. Windows에서는 `.exe` 파일의 경로를 지정합니다. 서버는 실행 파일과 같은 폴더의 `.env`에서 설정을 읽습니다.

```json
{
  "mcpServers": {
    "foundry-media": {
      "type": "local",
      "command": "/path/to/foundry-media-mcp/foundry-media-mcp",
      "args": [],
      "tools": ["*"]
    }
  }
}
```

### 프로젝트 등록

소스에서 `dotnet run`으로 실행하려면 다음 설정을 사용하세요. 프로젝트 루트의 `.env`에서 설정을 읽습니다.

```json
{
  "mcpServers": {
    "foundry-media": {
      "type": "local",
      "command": "dotnet",
      "args": ["run", "--project", "/path/to/foundry-media-mcp/src/FoundryMediaMcp/FoundryMediaMcp.csproj"],
      "tools": ["*"]
    }
  }
}
```

MCP 클라이언트가 표준 입력과 출력을 연결해야 하며, 터미널에서 단독 실행하면 요청을 기다립니다. 표준 출력은 MCP 메시지 전용입니다.

Speech 전용 키나 별도 입력 폴더를 사용하려면 `.env`에 `SPEECH_KEY` 또는 `INPUT_ROOT`를 설정하세요. MCP 설정의 `env` 항목을 함께 지정하면 비어 있지 않은 값이 서버의 `.env`보다 우선합니다.

사용자 설정에 키를 직접 입력하면 파일에 평문으로 저장될 수 있습니다. 설정 파일을 공유하지 말고 접근을 제한하세요. Copilot CLI의 저장소 수준 설정은 신뢰된 Git 저장소에서 적용됩니다.

이미지 생성과 음성 전사는 오래 걸릴 수 있습니다. 서버의 전체 요청 제한은 5분이므로 클라이언트 대기 시간은 그보다 넉넉하게 설정하세요.

Copilot CLI의 `copilot mcp add`는 `--timeout 360000`처럼 밀리초 단위 설정을 지원합니다. 위 설정 예시에는 별도의 대기 시간 설정이 포함되어 있지 않습니다. 등록 방식과 폴더 신뢰는 [CLI MCP 설정 문서](https://docs.github.com/en/copilot/how-tos/copilot-cli/customize-copilot/add-mcp-servers)를 참고하세요.

## 도구

| 도구 | 입력과 결과 |
|---|---|
| `generate_image` | 프롬프트로 PNG를 생성합니다. 기본 크기는 1024×1024이며 각 변의 최소 크기는 768입니다. `transparentBackground`는 해당 모델이 지원해야 합니다. |
| `edit_image` | PNG 또는 JPEG 파일 1~5개와 편집 지시를 받아 PNG를 저장합니다. |
| `text_to_speech` | 텍스트를 음성으로 저장합니다. 기본 음성은 `ko-KR-SunHiNeural`, 기본 형식은 `Mp3`입니다. 출력 형식은 `Wav`도 선택할 수 있으며, 스타일과 속도를 지정할 수 있습니다. |
| `list_voices` | 지역에서 사용할 수 있는 음성을 로케일별로 조회합니다. 기본 로케일은 `ko-KR`입니다. |
| `speech_to_text` | 로컬 오디오 파일을 빠른 전사 API로 전송하고 결과 텍스트를 반환합니다. 기본 로케일은 `ko-KR`입니다. |

이미지와 음성을 생성하면 저장된 파일의 절대 경로를 반환합니다. 이미지의 `includePreview`를 명시적으로 `true`로 설정하면 이미지도 인라인으로 반환합니다. 파일 이름이 겹치면 번호를 붙여 새 파일을 만들고 기존 파일은 덮어쓰지 않습니다.

전사는 `.wav`, `.mp3`, `.ogg`, `.opus`, `.spx`, `.flac`, `.wma`, `.aac`, `.amr`, `.webm` 확장자를 허용합니다. 파일 크기는 500,000,000바이트 미만이어야 합니다. 서비스의 5시간 미만 제한과 실제 코덱 지원 여부는 로컬에서 검사하지 않으므로 서비스 오류가 반환될 수 있습니다.

음성 합성 출력은 서비스 기준 최대 10분입니다.

## 파일과 오류 처리

- 입력 파일은 `OUTPUT_DIR` 또는 명시한 `INPUT_ROOT` 안에 있어야 합니다. `INPUT_ROOT`가 없으면 출력 폴더만 허용합니다.
- 경로를 정규화하고 심볼릭 링크와 Windows junction의 실제 대상이 허용 폴더 안에 있는지 확인합니다.
- 이 검사는 OS 권한을 대체하는 샌드박스가 아닙니다. 경로 검사와 파일 열기 사이에 다른 프로세스가 파일이나 링크를 바꾸는 경합이 남을 수 있으므로, 허용 폴더의 쓰기 권한은 신뢰할 수 있는 사용자에게만 부여하세요.
- HTTP 429 응답에 한해 최대 3회 시도합니다. `Retry-After` 대기는 0~60초로 제한하고 취소를 반영합니다. 요청 결과가 불확실한 네트워크 오류는 중복 생성과 과금을 피하려고 자동 재시도하지 않습니다.
- 서비스 오류는 상태 코드와 점검 안내를 반환하지만 원격 오류 본문은 반환하지 않습니다.

## 검증 상태

Windows x64와 Linux x64에서는 게시한 Native AOT 실행 파일로 모의 MCP 통합 테스트를 수행했습니다. macOS ARM64에서는 아직 게시하거나 실행하지 않았습니다.

실제 Azure 연동도 아직 검증하지 않았습니다. 특히 이미지 요청 전송 형식, 투명 배경, multipart 필드, 음성 목록과 Foundry 키의 Speech 재사용 가능성은 실제 리소스에서 별도로 확인해야 합니다.

참고:

- [MAI 이미지 모델](https://learn.microsoft.com/azure/foundry/foundry-models/how-to/use-foundry-models-mai-image)
- [Speech TTS REST API](https://learn.microsoft.com/azure/ai-services/speech-service/rest-text-to-speech)
- [빠른 전사 API](https://learn.microsoft.com/azure/ai-services/speech-service/fast-transcription-create)

## 기여

개발 환경, 테스트, CI와 릴리스 절차는 [기여 안내](CONTRIBUTING.md)를 참고하세요.
