# AGENTS.md

이 문서는 이 저장소에서 작업하는 코딩 에이전트가 지켜야 할 규칙을 정리합니다. 사용 방법과 설정 예시는 [README.md](README.md)를 참고합니다.

문서와 명령의 경로 구분자는 운영체제와 상관없이 `/`를 사용합니다.

## 1. 프로젝트 개요

.NET 11 기반 stdio MCP 서버로, Microsoft Foundry의 이미지 및 음성 API를 MCP 도구로 제공합니다.

| 경로 | 역할 |
| --- | --- |
| `src/FoundryMediaMcp/Program.cs` | 호스트 구성, 로깅과 MCP 도구 등록 |
| `src/FoundryMediaMcp/ImageTools.cs` | `generate_image`, `edit_image` 도구 |
| `src/FoundryMediaMcp/SpeechTools.cs` | `text_to_speech`, `list_voices`, `speech_to_text` 도구 |
| `src/FoundryMediaMcp/FoundrySettings.cs` | 환경 변수 읽기와 검증 |
| `src/FoundryMediaMcp/ApiHttp.cs` | HTTP 호출, 재시도와 오류 처리 |
| `src/FoundryMediaMcp/FileStore.cs` | 입력 경로 제한과 결과 파일 저장 |
| `src/FoundryMediaMcp/JsonModels.cs` | JSON 모델과 소스 생성 컨텍스트(`ToolJsonContext`) |
| `tests/FoundryMediaMcp.Tests/` | xUnit v3 테스트, 로컬 모의 서버와 MCP 테스트 클라이언트 |
| `Directory.Build.props` | 공통 MSBuild 속성 |
| `Directory.Packages.props` | 중앙 패키지 버전 관리 |
| `global.json` | .NET SDK 버전과 테스트 러너(Microsoft.Testing.Platform) 설정 |
| `FoundryMediaMcp.slnx` | 서버와 테스트 프로젝트를 포함한 솔루션 |

## 2. 개발 환경과 설정 파일

- SDK 버전은 `global.json`을 따릅니다. 임의로 바꾸지 않습니다.
- 공통 속성(`TargetFramework`, `Nullable`, `ImplicitUsings` 등)은 `Directory.Build.props`에 둡니다. 개별 `.csproj`에는 프로젝트 고유 속성만 둡니다.
- 패키지 버전은 `Directory.Packages.props`에서만 관리합니다. `.csproj`의 `PackageReference`에는 `Version`을 쓰지 않습니다.
- 패키지 버전은 메이저 버전 기준 플로팅(예: `11.*`, `4.*`)을 사용합니다. 메이저 버전을 올릴 때는 빌드와 전체 테스트를 다시 실행합니다.
- 새 프로젝트를 추가하면 `FoundryMediaMcp.slnx`에도 등록합니다.

## 3. 빌드와 테스트

저장소 루트에서 실행합니다.

```bash
dotnet build FoundryMediaMcp.slnx
dotnet test --solution FoundryMediaMcp.slnx
```

- 테스트 러너는 Microsoft.Testing.Platform입니다. 개별 프로젝트는 `dotnet test --project tests/FoundryMediaMcp.Tests/FoundryMediaMcp.Tests.csproj`로 실행합니다.
- 테스트는 로컬 모의 서버만 사용합니다. 실제 Azure 자격 증명을 테스트 프로세스에 전달하지 않습니다.
- 실제 Foundry 또는 Speech API 호출은 비용이 발생하므로 사용자의 명시적인 승인 없이 실행하지 않습니다.
- 테스트에서 비동기 API를 호출할 때는 `TestContext.Current.CancellationToken`을 전달합니다(`xUnit1051`).
- 새 동작이나 버그 수정에는 해당 동작을 검증하는 테스트를 추가합니다.

## 4. MCP와 Native AOT 제약

- 서버는 stdio 전송을 사용합니다. 표준 출력은 MCP 프로토콜 전용이므로 `Console.WriteLine` 등으로 표준 출력에 쓰지 않습니다. 로그는 표준 오류로 보냅니다.
- Native AOT 게시를 지원해야 합니다. 리플렉션 기반 JSON 직렬화, 동적 코드 생성, 런타임 어셈블리 로딩을 도입하지 않습니다.
- 새 JSON 모델은 `JsonModels.cs`의 `ToolJsonContext`에 등록합니다.
- 트리밍 또는 AOT 경고(`IL2xxx`, `IL3xxx`)를 억제하지 말고 원인을 해결합니다.
- 도구를 추가하거나 바꾸면 `McpServerTool` 특성의 이름과 `ReadOnly`, `Destructive`, `OpenWorld` 힌트를 실제 동작에 맞추고 README의 도구 목록도 갱신합니다.
- AOT에 영향을 주는 변경은 대상 런타임으로 게시한 실행 파일에 대해서도 테스트합니다. 게시 명령은 README를 참고합니다.

## 5. 보안과 파일 처리

- API 키, 엔드포인트의 실제 값, `.env` 파일 등 비밀 정보를 커밋하지 않습니다. 문서와 예시에는 `<local-secret>` 같은 자리 표시자를 사용합니다.
- 오류 메시지와 로그에 API 키, 원격 서버의 오류 본문을 노출하지 않습니다.
- 입력 파일은 `OUTPUT_DIR` 또는 `INPUT_ROOT` 안으로 제한합니다. 경로 검증을 우회하거나 완화하는 변경을 하지 않습니다.
- 재시도는 HTTP 429에 한해 최대 3회 시도합니다. 정책을 바꾸려면 사용자와 먼저 논의합니다.
- 환경 변수를 추가하거나 바꾸면 `FoundrySettings.cs`와 README의 환경 변수 표를 함께 갱신합니다.

## 6. 코드와 문서 규칙

- 코드 서식은 `.editorconfig`를 따릅니다.
- 네임스페이스와 프로젝트 이름은 `FoundryMediaMcp`를 사용합니다.
- 주석은 의도를 설명해야 하는 곳에만 작성합니다.
- 요청과 관계없는 리팩터링이나 파일 생성은 하지 않습니다.
- 사용자 문서(README 등)는 한국어로 작성합니다. 명령, 경로와 식별자는 원문 그대로 둡니다.
- 동작, 명령, 설정이 바뀌면 README를 같은 커밋에서 갱신합니다.

## 7. 커밋 규칙

### Atomic 커밋

- 하나의 커밋에는 하나의 논리적 변경만 담습니다. 기능 추가, 버그 수정, 리팩터링, 의존성 갱신, 문서 수정을 섞지 않습니다.
- 각 커밋은 그 자체로 빌드와 테스트가 통과해야 합니다.
- 관련된 코드, 테스트, 문서 변경은 같은 커밋에 포함합니다.
- 여러 변경이 섞여 있으면 파일 또는 hunk 단위로 나눠 스테이징한 뒤 여러 커밋으로 만듭니다.

### Conventional Commits

[Conventional Commits 1.0.0](https://www.conventionalcommits.org/en/v1.0.0/) 형식을 따릅니다.

```text
<type>[optional scope]: <description>

[optional body]

[optional footer(s)]
```

| type | 용도 |
| --- | --- |
| `feat` | 새 기능 |
| `fix` | 버그 수정 |
| `refactor` | 동작 변화 없는 코드 구조 변경 |
| `perf` | 성능 개선 |
| `test` | 테스트 추가 또는 수정 |
| `docs` | 문서만 변경 |
| `build` | 빌드 시스템, MSBuild 속성, 패키지 의존성 변경 |
| `ci` | CI 설정 변경 |
| `chore` | 그 외 유지 관리 작업 |

- 제목은 영어 명령형으로 쓰고, 소문자로 시작하며, 마침표로 끝내지 않습니다. 72자 이내로 작성합니다.
- scope는 필요할 때만 사용합니다. 예: `image`, `speech`, `settings`, `http`, `files`, `tests`, `deps`.
- 호환성이 깨지는 변경은 `!`를 붙이고(`feat(speech)!: ...`) 본문 또는 `BREAKING CHANGE:` 푸터에 설명합니다.
- 본문에는 무엇을 바꿨는지보다 왜 바꿨는지를 씁니다.

예시:

```text
feat(image): add size option to generate_image
fix(http): stop retrying after the third 429 response
build(deps): bump ModelContextProtocol to 2.*
docs: use forward slashes in README paths
```

### 푸시

- 별도 요청이 없는 한 커밋 후 항상 원격 저장소(`origin`)로 푸시합니다.
- 사용자가 커밋만 하라고 하거나 푸시하지 말라고 하면 푸시하지 않습니다.
- 푸시 전에 원격의 최신 변경을 가져와 통합합니다. 충돌이 생기면 해결한 뒤 빌드와 테스트를 다시 실행합니다.
- 사용자의 명시적인 승인 없이 강제 푸시(`--force`, `--force-with-lease`)하지 않습니다. 특히 `main` 브랜치에는 강제 푸시하지 않습니다.
- 푸시가 실패하면 실패 사실과 원인을 알리고, 푸시했다고 보고하지 않습니다.

## 8. Pull Request 규칙

- PR을 만들기 전에 기본 브랜치의 최신 변경을 통합하고 빌드와 테스트를 다시 실행합니다.
- 브랜치 이름은 `<type>/<short-description>` 형식을 사용합니다. 예: `feat/image-size-option`, `fix/retry-limit`.
- PR 제목은 Conventional Commits 형식을 따릅니다.
- PR 본문에는 다음을 포함합니다.
  - 변경 내용과 이유
  - 실행한 검증(빌드, 테스트, AOT 게시 여부)과 실행하지 않은 검증
  - 관련 이슈 링크(있는 경우)
  - 호환성이 깨지는 변경이나 환경 변수 변경(있는 경우)
- 하나의 PR에는 하나의 주제만 담습니다. 큰 변경은 여러 PR로 나눕니다.
- 실제 Azure 호출로 검증해야 하는 변경이면 PR 본문에 그 사실을 명시합니다.
