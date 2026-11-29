# Foundry 미디어 MCP 서버

Microsoft Foundry의 MAI 이미지 모델과 Azure Speech를 사용하는 로컬 stdio MCP 서버입니다.
별도 스킬 없이 이미지 생성과 편집, 음성 합성, 음성 목록 조회, 음성 전사를 사용할 수 있습니다.

## 준비

- 소스에서 빌드하거나 실행할 때: `global.json`에 지정된 .NET SDK
- 이미지 기능: MAI 이미지 모델이 배포된 Foundry 리소스의 엔드포인트와 API 키
- 음성 기능: Speech 리소스의 엔드포인트 또는 지역, API 키
- 소스에서 Native AOT로 게시할 때: 해당 OS의 네이티브 컴파일 도구. 자세한 내용은 [Native AOT 게시 안내](CONTRIBUTING.md#native-aot-게시)를 참고하세요.

이미지와 음성 도구는 각각 필요한 설정이 없어도 서버를 시작합니다. 해당 도구를 호출할 때 누락된 설정을 알려 줍니다.
실제 서비스 호출에는 요금이 발생할 수 있으며, 프롬프트와 선택한 입력 파일이 Azure로 전송됩니다.

## 환경 변수

| 변수 | 설명 |
|---|---|
| `FOUNDRY_ENDPOINT` | 이미지 API 엔드포인트. 예: `https://<resource>.services.ai.azure.com` |
| `FOUNDRY_API_KEY` | 이미지 API 키. `SPEECH_KEY`가 없을 때 음성 API에도 사용 |
| `MAI_IMAGE_DEPLOYMENT` | 이미지 모델 배포 이름. 기본값 `MAI-Image-2.7` |
| `SPEECH_ENDPOINT` | Speech 리소스 엔드포인트. 예: `https://<resource>.cognitiveservices.azure.com` |
| `SPEECH_REGION` | `SPEECH_ENDPOINT`가 없을 때 사용하는 Azure 지역. 예: `koreacentral` |
| `SPEECH_KEY` | Speech API 키. 없으면 `FOUNDRY_API_KEY` 사용 |
| `OUTPUT_DIR` | 결과 폴더의 절대 경로. 기본값은 사용자 홈 아래 `foundry-media-mcp-output` |
| `INPUT_ROOT` | 추가로 입력 파일을 읽을 수 있는 폴더의 절대 경로. 선택 사항 |

`SPEECH_ENDPOINT`와 `SPEECH_REGION`을 모두 설정하면 엔드포인트를 사용합니다. 같은 Foundry 키를
Speech에 사용할 수 있는지는 리소스 구성에 따라 다르며 실제 서비스로 확인하지 않았습니다.

서버가 Foundry 및 Speech 서비스에 연결할 때는 HTTPS를 사용합니다. 로컬 모의 테스트에서는
루프백 주소에만 HTTP를 허용합니다.
키를 소스 코드나 공유 설정에 넣지 말고 로컬 자격 증명 보관 방법과 파일 접근 권한을 확인하세요.
서버의 기본 로그에는 키, 프롬프트, 음성 내용과 원격 오류 본문을 기록하지 않습니다.

## 설치와 실행

[GitHub Releases](https://github.com/justinyoo/foundry-media-mcp-server/releases)에 파일이 게시되어 있다면
Windows x64, Linux x64 또는 macOS ARM64에 맞는 압축 파일을 내려받아 풉니다.
압축을 푸는 명령은 운영체제에 따라 다릅니다.

```powershell
# Windows x64
Expand-Archive -Path foundry-media-mcp-win-x64.zip -DestinationPath foundry-media-mcp
```

```bash
# Linux x64
mkdir -p foundry-media-mcp
tar -xzf foundry-media-mcp-linux-x64.tar.gz -C foundry-media-mcp
```

```bash
# macOS ARM64
mkdir -p foundry-media-mcp
tar -xzf foundry-media-mcp-osx-arm64.tar.gz -C foundry-media-mcp
```

릴리스가 없거나 직접 빌드하려면 저장소 루트에서 실행 파일을 게시합니다.
각 운영체제에서 해당 명령을 실행하세요.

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

게시된 실행 파일은 `artifacts/publish/<RID>/FoundryMediaMcp`에 있으며, Windows에서는 파일 이름 끝에
`.exe`가 붙습니다. Native AOT 게시의 사전 조건과 테스트 방법은 [기여 안내](CONTRIBUTING.md#native-aot-게시)를 참고하세요.

소스에서 `dotnet run --project src/FoundryMediaMcp/FoundryMediaMcp.csproj`로 실행할 수도 있습니다.
MCP 클라이언트가 표준 입력과 출력을 연결해야 하며, 터미널에서 단독 실행하면 요청을 기다립니다.
표준 출력은 MCP 메시지 전용입니다.

## Copilot에 등록

GitHub Copilot CLI의 사용자 설정 `~/.copilot/mcp-config.json`에 로컬 서버를 추가하거나,
Copilot 앱의 프로젝트 설정에서 MCP 서버를 추가합니다. 아래 예제의 경로와 플레이스홀더를
자신의 값으로 바꾸세요.

```json
{
  "mcpServers": {
    "foundry-media": {
      "type": "local",
      "command": "C:/absolute/path/FoundryMediaMcp.exe",
      "args": [],
      "env": {
        "FOUNDRY_ENDPOINT": "https://<resource>.services.ai.azure.com",
        "FOUNDRY_API_KEY": "<local-secret>",
        "SPEECH_ENDPOINT": "https://<resource>.cognitiveservices.azure.com",
        "OUTPUT_DIR": "C:/absolute/path/foundry-media-mcp-output"
      },
      "tools": ["*"]
    }
  }
}
```

Linux x64에서는 `command`와 `OUTPUT_DIR`에 해당 Linux 시스템의 절대 경로를 지정합니다.

```json
{
  "mcpServers": {
    "foundry-media": {
      "type": "local",
      "command": "/absolute/path/foundry-media-mcp/FoundryMediaMcp",
      "args": [],
      "env": {
        "FOUNDRY_ENDPOINT": "https://<resource>.services.ai.azure.com",
        "FOUNDRY_API_KEY": "<local-secret>",
        "SPEECH_ENDPOINT": "https://<resource>.cognitiveservices.azure.com",
        "OUTPUT_DIR": "/absolute/path/foundry-media-mcp-output"
      },
      "tools": ["*"]
    }
  }
}
```

macOS ARM64도 같은 설정 구조를 사용하며, `command`와 `OUTPUT_DIR`은 해당 Mac의 절대 경로로 바꿉니다.

```json
{
  "mcpServers": {
    "foundry-media": {
      "type": "local",
      "command": "/absolute/path/foundry-media-mcp/FoundryMediaMcp",
      "args": [],
      "env": {
        "FOUNDRY_ENDPOINT": "https://<resource>.services.ai.azure.com",
        "FOUNDRY_API_KEY": "<local-secret>",
        "SPEECH_ENDPOINT": "https://<resource>.cognitiveservices.azure.com",
        "OUTPUT_DIR": "/absolute/path/foundry-media-mcp-output"
      },
      "tools": ["*"]
    }
  }
}
```

`SPEECH_KEY`를 따로 쓰거나 외부 입력을 허용하려면 `env`에 `SPEECH_KEY` 또는 `INPUT_ROOT`를 추가합니다.
사용자 설정에 키를 직접 입력하면 해당 파일에 평문으로 저장될 수 있으므로 공유하지 말고 접근을 제한하세요.
저장소 수준 MCP 설정은 키를 직접 포함하지 않고 `${VAR}` 환경 변수 참조를 사용할 수 있습니다.
Copilot CLI의 저장소 수준 설정은 신뢰된 Git 저장소에서 적용됩니다.

이미지 생성과 음성 전사는 오래 걸릴 수 있습니다. 서버의 전체 요청 제한은 5분이며,
클라이언트 대기 시간은 그보다 넉넉하게 설정하세요. Copilot CLI의 `copilot mcp add`는
`--timeout 360000`처럼 밀리초 단위 설정을 지원합니다. 설정 예시는 자동으로 적용하지 않습니다.
[CLI MCP 설정 문서](https://docs.github.com/en/copilot/how-tos/copilot-cli/customize-copilot/add-mcp-servers)에서
등록 방식과 폴더 신뢰를 확인할 수 있습니다.

## 도구

| 도구 | 입력과 결과 |
|---|---|
| `generate_image` | 프롬프트로 PNG를 생성합니다. 기본 크기는 1024×1024이며 각 변은 최소 768입니다. `transparentBackground`는 해당 모델이 지원해야 합니다. |
| `edit_image` | PNG 또는 JPEG 파일 1~5개와 편집 지시를 받아 PNG를 저장합니다. |
| `text_to_speech` | 텍스트를 음성으로 저장합니다. 기본 음성은 `ko-KR-SunHiNeural`, 기본 형식은 `Mp3`이며 `Wav`, 스타일과 속도를 선택할 수 있습니다. |
| `list_voices` | 지역에서 사용할 수 있는 음성을 로캘별로 조회합니다. 기본 로캘은 `ko-KR`입니다. |
| `speech_to_text` | 로컬 오디오 파일을 빠른 전사 API로 전송하고 결과 텍스트를 반환합니다. 기본 로캘은 `ko-KR`입니다. |

이미지와 음성 생성은 저장된 파일의 절대 경로를 반환합니다. 이미지의 `includePreview`를 명시적으로
`true`로 설정하면 이미지도 인라인으로 반환합니다. 파일 이름이 충돌하면 번호를 붙여 새 파일을 만들며
기존 파일은 덮어쓰지 않습니다.

전사는 `.wav`, `.mp3`, `.ogg`, `.opus`, `.spx`, `.flac`, `.wma`, `.aac`, `.amr`, `.webm` 확장자를
허용합니다. 파일 크기는 정확히 500,000,000바이트 미만이어야 합니다. 서비스의 5시간 미만 제한과
실제 코덱 지원 여부는 로컬에서 검사하지 않으므로 서비스 오류가 반환될 수 있습니다.
음성 합성의 출력 길이 제한은 서비스 기준 최대 10분입니다.

## 파일과 오류 처리

- 입력 파일은 `OUTPUT_DIR` 또는 명시한 `INPUT_ROOT` 안에 있어야 합니다. `INPUT_ROOT`가 없으면 출력 폴더만 허용합니다.
- 경로를 정규화하고 심볼릭 링크와 Windows junction의 실제 대상이 허용 폴더 안에 있는지 확인합니다.
- 이 검사는 OS 권한을 대체하는 샌드박스가 아닙니다. 경로 검사와 파일 열기 사이에 다른 프로세스가 파일이나 링크를 바꾸는 경합이 남을 수 있으므로, 허용 폴더의 쓰기 권한을 신뢰할 수 있는 사용자로 제한하세요.
- HTTP 429만 최대 3회 시도합니다. `Retry-After` 대기는 0~60초로 제한하고 취소를 반영합니다. 요청 결과가 불확실한 네트워크 오류는 중복 생성과 과금을 피하려고 자동 재시도하지 않습니다.
- 서비스 오류는 상태 코드와 점검 안내를 반환하지만 원격 오류 본문은 반환하지 않습니다.

## 검증 상태

Windows x64와 Linux x64에서는 게시한 Native AOT 실행 파일로 모의 MCP 통합 테스트를 수행했습니다.
macOS ARM64에서는 아직 게시하거나 실행하지 않았습니다.

실제 Azure 연동도 아직 검증하지 않았습니다. 특히 이미지 요청 전송 형식, 투명 배경, multipart 필드,
음성 목록과 Foundry 키의 Speech 재사용 가능성은 실제 리소스에서 별도로 확인해야 합니다.

참고: [MAI 이미지 모델](https://learn.microsoft.com/azure/foundry/foundry-models/how-to/use-foundry-models-mai-image),
[Speech TTS REST API](https://learn.microsoft.com/azure/ai-services/speech-service/rest-text-to-speech),
[빠른 전사 API](https://learn.microsoft.com/azure/ai-services/speech-service/fast-transcription-create).

## 기여

개발 환경, 테스트, CI와 릴리스 절차는 [기여 안내](CONTRIBUTING.md)를 참고하세요.
