# 기여 안내

기여하기 전에 [행동 강령](CODE_OF_CONDUCT.md)을 확인해 주세요. 보안 취약점은 공개 이슈 대신 [보안 정책](SECURITY.md)에 따라 신고해 주세요.

## 개발 환경

`global.json`에 지정된 .NET SDK를 설치한 뒤 저장소 루트에서 다음 명령을 실행하세요.

```sh
dotnet restore FoundryMediaMcp.slnx
dotnet build FoundryMediaMcp.slnx
dotnet test --solution FoundryMediaMcp.slnx
```

## 테스트

개별 테스트 프로젝트를 실행할 수도 있습니다.

```sh
dotnet test --project tests/FoundryMediaMcp.Tests/FoundryMediaMcp.Tests.csproj
```

테스트는 임시 폴더와 루프백 모의 서버를 사용하며 실제 서비스에 요청하지 않습니다. 통합 테스트에서 MCP 서버를 실행할 때는 기존 Foundry와 Speech의 자격 증명과 엔드포인트 환경 변수를 제거합니다.

실제 Azure 자격 증명을 테스트 프로세스에 전달하지 마세요. 실제 Foundry 또는 Speech API를 호출하면 비용이 발생할 수 있습니다.

게시한 Native AOT 실행 파일로 통합 테스트를 실행하려면 `FOUNDRY_MEDIA_MCP_TEST_EXECUTABLE`에 해당 실행 파일의 절대 경로를 설정한 뒤 테스트를 실행하세요.

## Native AOT 게시

게시할 OS에 네이티브 컴파일 도구를 설치해야 합니다. 자세한 내용은 [.NET Native AOT 필수 구성 요소](https://learn.microsoft.com/dotnet/core/deploying/native-aot/#prerequisites)를 참고하세요.

각 명령은 해당 OS에서 실행합니다. Native AOT는 다른 OS에서 교차 컴파일하는 것을 전제로 하지 않습니다.

```sh
# Windows x64
dotnet publish src/FoundryMediaMcp/FoundryMediaMcp.csproj -c Release -r win-x64 --self-contained true -o artifacts/publish/win-x64

# Linux x64
dotnet publish src/FoundryMediaMcp/FoundryMediaMcp.csproj -c Release -r linux-x64 --self-contained true -o artifacts/publish/linux-x64

# macOS ARM64
dotnet publish src/FoundryMediaMcp/FoundryMediaMcp.csproj -c Release -r osx-arm64 --self-contained true -o artifacts/publish/osx-arm64
```

게시된 실행 파일은 `artifacts/publish/<RID>/foundry-media-mcp`에 있습니다. Windows 실행 파일에는 `.exe` 확장자가 붙습니다.

## CI와 릴리스

`main` 푸시와 PR에서 Windows x64, macOS ARM64, Ubuntu Linux x64의 빌드와 테스트를 실행합니다.

`v1.0.0` 또는 `v1.0.0-preview`처럼 `v`로 시작하는 SemVer 2.0.0 태그를 푸시하면 다음 순서로 릴리스를 게시합니다.

1. 각 운영체제에서 Native AOT 실행 파일을 게시하고 테스트합니다.
2. 모든 빌드와 테스트가 통과하면 Windows 실행 파일은 ZIP으로, macOS와 Linux 실행 파일은 `tar.gz`로 묶어 GitHub Release에 게시합니다.

`-preview`와 `-preview.*` 태그는 이름을 유지하지만 GitHub에서 정식 최신 릴리스로 게시합니다. 그 밖의 시험판 태그는 사전 릴리스로 표시하며, 형식이 올바르지 않은 태그는 릴리스를 생성하지 않습니다.

## 변경 사항 제출

1. `main`의 최신 변경을 바탕으로 `feat/`, `fix/`, `docs/` 등으로 시작하는 브랜치를 만듭니다.
2. 변경에 필요한 테스트와 문서를 함께 수정하고 빌드와 테스트를 실행합니다.
3. 논리적 변경은 하나씩 커밋하고 [Conventional Commits](https://www.conventionalcommits.org/) 형식을 따릅니다.
4. PR을 만들 때 변경 이유, 검증 결과와 실행하지 않은 검증, 관련 이슈를 적습니다.
   호환성이 깨지는 변경이나 환경 변수 변경이 있으면 함께 설명합니다.

버그와 기능 요청은 각각 [버그 양식](.github/ISSUE_TEMPLATE/bug_report.yml)과 [기능 요청 양식](.github/ISSUE_TEMPLATE/feature_request.yml)을 이용해 주세요. 추가 개발 규칙은 [AGENTS.md](AGENTS.md)를 참고하세요.
