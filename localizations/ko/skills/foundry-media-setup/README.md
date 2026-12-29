# Foundry Media Setup

[English](../../../../skills/foundry-media-setup/README.md) | 한국어

AI 에이전트가 [Foundry Media MCP 서버](../../README.md)를 설치하고 설정하며, 도구가 동작하지 않는 원인을 찾도록 돕는 스킬입니다. 다음 내용을 다룹니다.

- **설치**: `npx`, `dnx`, 전역 설치, 설치 스크립트 중에서 방법 선택, GitHub Copilot CLI에 서버 등록
- **설정**: 설치 방법에 맞는 `init` 명령, 누락된 설정 찾기
- **폴더**: 입력 파일을 두어야 하는 위치
- **인증과 권한**: 잘못된 API 키, Microsoft Entra ID 로그인, 누락된 역할
- **동영상 모델**: `Fal.EnableDeploy` 등록과 fal 모델 배포

에이전트는 사용자가 명령을 승인한 뒤에만 설치하거나 등록합니다. 이 스킬은 API 키를 요청하지 않습니다. 키는 사용자가 자신의 터미널에서 `init`에 직접 입력합니다.

## 설치

```sh
npx skills add justinyoo/foundry-media-mcp-server --skill foundry-media-setup
```

다른 설치 방법과 업데이트 및 제거 방법은 [에이전트 스킬](../../docs/skills.md)을 참고하십시오.

## 사용

```text
/foundry-media-setup 서버를 설치하고 Copilot CLI에 등록해 줘.
```

```text
/foundry-media-setup generate_image에서 FOUNDRY_ENDPOINT가 설정되지 않았다고 나와.
```

전체 지침은 [SKILL.md](../../../../skills/foundry-media-setup/SKILL.md)에 있습니다.
