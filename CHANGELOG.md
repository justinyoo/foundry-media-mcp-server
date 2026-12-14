# 변경 이력

## 미출시

### 추가

- 실제 터미널에서 키를 표시하지 않고 `.env`를 생성·수정하는 `foundry-media-mcp init` 명령을 추가했습니다. 기존 값·주석을 보존하고 저장 전에 확인하며, Linux/macOS에서는 파일 권한을 600으로 제한합니다.

### 변경

- `-preview`와 `-preview.*` 태그를 사전 릴리스가 아닌 정식 최신 릴리스로 게시합니다. 그 밖의 시험판 태그는 계속 사전 릴리스로 게시합니다.
- README의 "로캘"을 "로케일"로 고쳤습니다.

## v1.0.0-preview.20261130-01 (2026-11-30)

### 추가

- Microsoft Foundry 이미지 생성 및 편집과 Azure Speech 음성 도구를 제공하는 stdio MCP 서버
- .NET 솔루션, 로컬 모의 서버 기반 테스트와 Native AOT 게시 구성
- `.env` 파일을 통한 환경 변수 설정
- Windows, Linux, macOS용 Native AOT 실행 파일을 빌드해 GitHub Release에 게시하는 CI
- 최신 릴리스를 홈 디렉터리에 설치하는 PowerShell 및 Bash 스크립트
