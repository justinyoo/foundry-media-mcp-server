# Copilot 설정

## 소스에서 빌드 및 게시

소스에서 `init`을 실행할 때는 저장소 루트에서 다음 명령을 실행합니다.

```bash
dotnet run --project src/FoundryMediaMcp/FoundryMediaMcp.csproj -- init
```

릴리스가 없거나 직접 빌드하려면 대상 운영체제의 저장소 루트에서 다음 명령으로 실행 파일을 게시합니다.

```powershell
# Windows
dotnet publish src/FoundryMediaMcp/FoundryMediaMcp.csproj `
    -c Release -r win-x64 --self-contained true -o artifacts/publish/win-x64
```

```bash
# Linux
dotnet publish src/FoundryMediaMcp/FoundryMediaMcp.csproj \
    -c Release -r linux-x64 --self-contained true -o artifacts/publish/linux-x64
```

```bash
# macOS
dotnet publish src/FoundryMediaMcp/FoundryMediaMcp.csproj \
    -c Release -r osx-arm64 --self-contained true -o artifacts/publish/osx-arm64
```

게시된 실행 파일은 `artifacts/publish/<RID>/fmmcp`에 위치하며, Windows에서는 `.exe` 확장자가 붙습니다.

직접 게시한 실행 파일도 `init` 인자로 설정할 수 있습니다. MCP 클라이언트에 서버를 등록할 때는 `init` 인자를 전달하지 마십시오.

Native AOT 게시의 사전 조건과 테스트 방법은 [기여 안내](../../../CONTRIBUTING.md#native-aot-publishing)를 참고하십시오.

## `foundry-media-mcp`에서 업그레이드

이전 버전은 `foundry-media-mcp` 명령을 `~/foundry-media-mcp`에 설치하고 같은 폴더의 `.env`를 읽었습니다. 업그레이드하려면 다음 순서로 진행하십시오.

1. `fmmcp`를 설치하거나 게시한 뒤 `fmmcp init`을 실행합니다. 이전 설정을 불러와 `~/.fmmcp/.env`에 저장합니다.
2. MCP 설정의 `command`를 `fmmcp`의 경로로 바꿉니다.
3. `~/foundry-media-mcp`를 삭제합니다. 이 폴더의 `.env`에는 API 키가 들어 있을 수 있습니다.

## GitHub Copilot CLI에 등록

GitHub Copilot CLI의 사용자 설정 `~/.copilot/mcp-config.json`을 직접 편집하거나 `/mcp add` 폼에서 서버와 환경 변수를 입력할 수 있습니다. 설정을 저장해 두므로 실행할 때마다 다시 입력할 필요가 없습니다.

### AOT 바이너리 등록

네이티브 바이너리를 등록할 때는 아래 설정의 `/path/to/home`을 홈 디렉터리의 전체 경로로 바꾸거나, 직접 게시한 실행 파일의 경로를 사용하십시오. Windows에서는 `.exe` 파일 경로를 지정합니다. 서버는 `~/.fmmcp/.env`에서 설정을 읽습니다.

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

### 소스 프로젝트 등록

소스에서 `dotnet run`으로 실행하려면 다음 설정을 사용합니다. 서버는 `~/.fmmcp/.env`에서 설정을 읽습니다.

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

### 클라이언트 요구 사항 및 타임아웃

MCP 클라이언트가 표준 입력과 표준 출력을 연결해야 하며, 터미널에서 단독으로 실행하면 요청을 대기합니다. 표준 출력은 MCP 메시지 전용입니다.

Speech 전용 키나 별도 입력 폴더를 사용하려면 `.env`에 `SPEECH_KEY` 또는 `INPUT_ROOT`를 설정합니다. MCP 설정의 `env` 항목을 함께 지정하면 비어 있지 않은 값이 서버의 `.env` 파일보다 우선합니다.

사용자 설정에 키를 직접 입력하면 평문으로 저장될 수 있습니다. 설정 파일을 공유하지 말고 접근을 제한하십시오. Copilot CLI의 저장소 수준 설정은 신뢰된 Git 저장소에서만 적용됩니다.

이미지 생성과 음성 전사는 오래 걸릴 수 있습니다. 서버의 전체 요청 제한 시간은 5분이므로 클라이언트 타임아웃은 그보다 넉넉하게 설정하십시오.

Copilot CLI의 `copilot mcp add`는 `--timeout 360000`처럼 밀리초 단위 타임아웃을 지원합니다. 위 설정 예시에는 별도의 타임아웃 설정이 포함되어 있지 않습니다. 등록 방식과 폴더 신뢰에 관한 자세한 내용은 [CLI MCP 설정 문서](https://docs.github.com/en/copilot/how-tos/copilot-cli/customize-copilot/add-mcp-servers)를 참고하십시오.
