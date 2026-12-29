# Foundry Media Generate

[English](../../../../skills/foundry-media-generate/README.md) | 한국어

[Foundry Media MCP 서버](../../README.md)의 도구 여러 개가 필요한 이미지, 동영상, 음성 작업을 AI 에이전트가 끝까지 진행하도록 안내하는 스킬입니다. 다음 작업을 다룹니다.

- **이미지**: 이미지를 단계별로 다듬기, 투명 배경, 알아보기 쉬운 파일 이름
- **동영상**: 모델 선택, 동영상이 과금되기 전에 모든 클립과 설정 승인받기, 시간이 초과되어도 과금되는 작업을 자동으로 다시 시작하지 않기
- **음성**: 음성 선택, 10분 제한에 가까운 내레이션 나누기
- **결합 작업**: 스토리보드로 동영상 만들기, 녹음을 전사해 요약이나 번역을 내레이션으로 만들기

먼저 MCP 서버를 등록해야 합니다. 설정이나 권한이 없다면 [`foundry-media-setup`](../foundry-media-setup/README.md)을 사용합니다.

## 설치

```sh
npx skills add justinyoo/foundry-media-mcp-server --skill foundry-media-generate
```

다른 설치 방법과 업데이트 및 제거 방법은 [에이전트 스킬](../../docs/skills.md)을 참고하십시오.

## 사용

```text
/foundry-media-generate 이 스토리보드로 9:16 제품 티저 클립 세 개를 만들어 줘.
```

전체 지침은 [SKILL.md](../../../../skills/foundry-media-generate/SKILL.md)에 있습니다.
