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

컴퓨터의 아키텍처가 다르면 런타임 식별자(`win-x64`, `linux-x64`, `osx-arm64`)를 바꿔서 실행합니다. 지원하는 런타임 식별자는 `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `osx-x64`, `osx-arm64`입니다.

게시된 실행 파일은 `artifacts/publish/<RID>/foundry-media`에 위치하며, Windows에서는 `.exe` 확장자가 붙습니다.

직접 게시한 실행 파일도 `init` 인자로 설정할 수 있습니다. MCP 클라이언트에 서버를 등록할 때는 `init` 인자를 전달하지 마십시오.

Native AOT 게시의 사전 조건과 테스트 방법은 [기여 안내](../../../CONTRIBUTING.md#native-aot-publishing)를 참고하십시오.

## GitHub Copilot CLI에 등록

[플러그인](plugin.md)을 설치하면 서버가 자동으로 등록됩니다. 실행 방법이나 버전, 타임아웃을 직접 정하고 싶을 때처럼 서버를 직접 등록하려면 아래 내용을 따르십시오.

GitHub Copilot CLI의 사용자 설정 `~/.copilot/mcp-config.json`을 직접 편집하거나 `/mcp add` 폼에서 서버와 환경 변수를 입력할 수 있습니다. 설정을 저장해 두므로 실행할 때마다 다시 입력할 필요가 없습니다.

서버를 등록하기 전에 `init`을 한 번 실행합니다. 설치 방법별 명령은 [빠른 시작](../README.md#3-설정-초기화)을 참고하십시오. 어떤 방법을 사용하든 서버는 `~/.foundry-media/.env`에서 설정을 읽습니다.

### npm 패키지 등록

[Node.js 22+](https://nodejs.org/)가 필요합니다. `npx`는 처음 실행할 때 서버를 다운로드하고, 그 뒤로는 항상 최신 버전을 사용합니다.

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

- 특정 버전을 계속 사용하려면 `foundry-media@<version>`으로 지정합니다.
- 첫 정식 버전이 나올 때까지는 프리뷰를 `latest` 태그로 게시합니다. 그 뒤에 프리뷰를 받으려면 `foundry-media@next`를 사용합니다.

### NuGet 패키지 등록

[.NET SDK 10+](https://dotnet.microsoft.com/download)가 필요합니다. `dnx`는 처음 실행할 때 서버를 다운로드합니다. 그 뒤로는 시작할 때마다 새 버전을 확인하지만, nuget.org가 바로 응답하지 않으면 다운로드해 둔 버전을 사용합니다.

```json
{
  "mcpServers": {
    "foundry-media": {
      "type": "local",
      "command": "dnx",
      "args": ["foundry-media", "--prerelease", "--yes", "--verbosity", "quiet"],
      "tools": ["*"]
    }
  }
}
```

- 프리뷰 버전만 있는 동안에는 `--prerelease`가 필요합니다. 이 옵션이 없으면 `dnx`가 패키지를 찾을 수 없다고 표시합니다.
- `--verbosity quiet`는 MCP 메시지 전용인 표준 출력에 `dnx`의 메시지가 섞이지 않게 합니다.
- 특정 버전을 계속 사용하려면 `foundry-media@<version>`으로 지정하고 `--prerelease`를 뺍니다. 두 가지를 함께 사용할 수 없습니다.

### 설치한 명령 등록

서버를 시작할 때마다 새 버전을 확인하지 않게 하려면 `npm install --global foundry-media` 또는 `dotnet tool install --global foundry-media --prerelease`로 명령을 설치합니다. 그런 다음 `command`를 `foundry-media`로, `args`를 `[]`로 설정합니다. 설치된 버전은 `foundry-media --version`으로 확인합니다.

### AOT 바이너리 등록

네이티브 바이너리를 등록할 때는 아래 설정의 `/path/to/home`을 홈 디렉터리의 전체 경로로 바꾸거나, 직접 게시한 실행 파일의 경로를 사용하십시오. Windows에서는 `.exe` 파일 경로를 지정합니다.

```json
{
  "mcpServers": {
    "foundry-media": {
      "type": "local",
      "command": "/path/to/home/.foundry-media/bin/foundry-media",
      "args": [],
      "tools": ["*"]
    }
  }
}
```

### 소스 프로젝트 등록

소스에서 `dotnet run`으로 실행하려면 다음 설정을 사용합니다.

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

Speech 전용 키나 다른 입력 폴더를 사용하려면 `.env`에 `SPEECH_KEY` 또는 `FOUNDRY_MEDIA_INPUT_DIR`을 설정합니다. MCP 설정의 `env` 항목을 함께 지정하면 비어 있지 않은 값이 서버의 `.env` 파일보다 우선합니다.

사용자 설정에 키를 직접 입력하면 평문으로 저장될 수 있습니다. 설정 파일을 공유하지 말고 접근을 제한하십시오. Copilot CLI의 저장소 수준 설정은 신뢰된 Git 저장소에서만 적용됩니다.

이미지 생성과 음성 전사는 오래 걸릴 수 있습니다. 서버는 5분이 지나면 요청을 중단합니다. 클라이언트가 그 전에 대기를 중단하면 결과는 받지 못하지만 요금은 청구될 수 있습니다. 이를 막기 위해 서버는 진행 상황을 요청한 클라이언트에 10초마다 진행 알림을 보냅니다. GitHub Copilot CLI는 진행 상황을 요청하며, 알림이 오는 동안 계속 기다립니다. 사용하는 클라이언트가 진행 알림을 받아도 타임아웃을 늘리지 않는다면 타임아웃을 5분보다 길게 설정하십시오.

`npx`나 `dnx`를 사용하면 처음 시작할 때 약 10MB를 다운로드합니다. 다운로드가 끝나기 전에 클라이언트가 대기를 중단하면, 터미널에서 `init`이나 서버 실행 명령을 한 번 실행해 서버를 미리 캐시에 저장하십시오.

Copilot CLI의 `copilot mcp add`는 `--timeout 360000`처럼 밀리초 단위 타임아웃을 지원합니다. `1.0.0-preview.20261230-01` 이하의 서버는 진행 알림을 보내지 않으므로 이 옵션을 사용하십시오. 위 설정 예시에는 별도의 타임아웃 설정이 포함되어 있지 않습니다. 등록 방식과 폴더 신뢰에 관한 자세한 내용은 [CLI MCP 설정 문서](https://docs.github.com/en/copilot/how-tos/copilot-cli/customize-copilot/add-mcp-servers)를 참고하십시오.
