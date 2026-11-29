# 기여 안내

기여하기 전에 [행동 강령](CODE_OF_CONDUCT.md)을 확인해 주세요.
보안 취약점은 공개 이슈 대신 [보안 정책](SECURITY.md)에 따라 신고해 주세요.

## 개발 환경

`global.json`에 지정된 .NET SDK를 설치하고 저장소 루트에서 다음 명령을 실행합니다.

```sh
dotnet restore FoundryMediaMcp.slnx
dotnet build FoundryMediaMcp.slnx
dotnet test --solution FoundryMediaMcp.slnx
```

테스트는 로컬 모의 서버를 사용합니다. 실제 Azure 자격 증명을 테스트에 전달하지 마세요.
실제 Foundry 또는 Speech API 호출은 비용이 발생할 수 있습니다.
Native AOT 게시 방법은 [README](README.md)를 참고하세요.

## 변경 사항 제출

1. `main`의 최신 변경을 바탕으로 `feat/`, `fix/`, `docs/` 등으로 시작하는 브랜치를 만듭니다.
2. 변경에 필요한 테스트와 문서를 함께 수정하고 빌드와 테스트를 실행합니다.
3. 하나의 논리적 변경을 하나의 커밋으로 작성하고 [Conventional Commits](https://www.conventionalcommits.org/) 형식을 따릅니다.
4. PR을 만들 때 변경 이유, 검증 결과와 실행하지 않은 검증, 관련 이슈를 적습니다.
   호환성이 깨지는 변경이나 환경 변수 변경이 있으면 함께 설명합니다.

버그와 기능 요청은 각각 [버그 양식](.github/ISSUE_TEMPLATE/bug_report.yml)과
[기능 요청 양식](.github/ISSUE_TEMPLATE/feature_request.yml)을 이용해 주세요.
추가 개발 규칙은 [AGENTS.md](AGENTS.md)를 참고하세요.
