# 도구와 동작

## 도구

| 도구 | 입력과 결과 |
|---|---|
| `generate_image` | 프롬프트로 PNG 이미지를 생성합니다. 기본 크기는 1024×1024이며 각 변의 최소 크기는 768입니다. `transparentBackground`는 배포된 모델이 지원해야 합니다. |
| `edit_image` | PNG 또는 JPEG 파일 1~5개와 편집 지시를 받아 결과 PNG를 저장합니다. |
| `generate_video` | 텍스트로 동영상을 만드는 작업을 시작하고 작업 ID를 반환합니다. `imagePath`를 지정하면 이미지로 동영상을 만듭니다. `prompt`와 `model`은 필수입니다. |
| `get_video_status` | 작업 ID를 받아 `IN_QUEUE`, `IN_PROGRESS`, `COMPLETED`, `FAILED` 중 하나를 반환합니다. 실패한 작업은 이유도 함께 반환합니다. |
| `download_video` | 완료된 작업의 ID를 받아 MP4를 저장합니다. |
| `text_to_speech` | 텍스트를 오디오 파일로 합성합니다. 기본 음성은 `ko-KR-SunHiNeural`, 기본 형식은 `Mp3`입니다. `Wav` 출력도 지원하며, 말하기 스타일과 속도를 선택적으로 지정할 수 있습니다. |
| `list_voices` | 지역에서 사용할 수 있는 음성을 로케일(Locale)별로 조회합니다. 기본 로케일은 `ko-KR`입니다. |
| `speech_to_text` | 로컬 오디오 파일을 빠른 전사(Fast Transcription) API로 전송하고 전사된 텍스트를 반환합니다. 기본 로케일은 `ko-KR`입니다. |

이미지나 음성을 생성하거나 동영상을 다운로드하면 저장된 파일의 절대 경로를 반환합니다. 이미지의 경우 `includePreview`를 명시적으로 `true`로 설정하면 이미지도 인라인으로 함께 반환합니다. 파일 이름이 기존 파일과 겹치면 기존 파일을 덮어쓰지 않고 숫자 접미사를 붙여 새 파일로 저장합니다.

### 동영상 생성

동영상 생성에는 보통 1~5분이 걸리므로 세 단계로 나누어 호출합니다. `generate_video`로 작업을 시작하고, `get_video_status`로 상태를 확인한 뒤, `download_video`로 결과를 저장합니다. 작업 ID(예: `kling-v3-pro:<request-id>`)에 작업을 찾는 데 필요한 정보가 모두 들어 있어 서버를 다시 시작한 뒤에도 사용할 수 있습니다. 단, 작업을 만든 Foundry 리소스에서만 사용할 수 있습니다.

| `model` | `durationSeconds`(기본값) | `resolution` | `aspectRatio` |
|---|---|---|---|
| `KlingV3Pro` | 3~15 (5) | 지정할 수 없음 | `16:9`, `9:16`, `1:1` |
| `Ltx25Fast` | 6~20 사이의 짝수. `1440p`와 `2160p`에서는 최대 10 (6) | `720p`, `1080p`, `1440p`, `2160p` | `16:9`, `9:16` |
| `Ltx25Pro` | 6, 8, 10 (6) | `720p`, `1080p` | `16:9`, `9:16` |
| `MiniMaxH3Max`, `MiniMaxH3MaxTurbo` | 1~15 (5) | `480P`, `768P`, `1080P` | `21:9`, `16:9`, `4:3`, `1:1`, `3:4`, `9:16` |

- `resolution`이나 `aspectRatio`를 생략하면 서비스가 모델의 기본값을 사용합니다. 요금은 모델, 길이, 해상도에 따라 달라집니다.
- `imagePath`에는 10MB 이하의 PNG 또는 JPEG 파일을 지정하며, 이 이미지가 첫 프레임이 됩니다. 이미지를 지정하면 LTX 모델만 `aspectRatio`(`auto` 포함)를 받고, 다른 모델은 이미지의 비율을 따릅니다.
- `generateAudio`를 `false`로 지정하지 않으면 동영상에 소리가 포함됩니다. MiniMax 모델은 항상 소리를 넣으므로 `false`를 지정하면 오류를 반환합니다.
- `generate_video`는 작업을 시작하기 전에 `FOUNDRY_MEDIA_OUTPUT_DIR`에 쓸 수 있는지 확인하므로, 폴더 설정이 잘못되어도 요금이 발생하지 않습니다.
- `generate_video`를 호출할 때마다 과금 대상인 새 작업이 시작되며, 동영상을 다운로드하지 않아도 마찬가지입니다. 시간 초과나 네트워크 오류로 호출이 실패해도 작업은 이미 시작되었을 수 있습니다.
- 완성된 동영상은 나중에 서비스에서 삭제될 수 있으므로 되도록 빨리 다운로드하십시오.
- Sora, 참조 동영상 입력(reference-to-video), 끝 프레임, 멀티샷 프롬프트, 작업 취소는 지원하지 않습니다.

### 오디오

전사는 `.wav`, `.mp3`, `.ogg`, `.opus`, `.spx`, `.flac`, `.wma`, `.aac`, `.amr`, `.webm` 확장자를 허용합니다. 파일 크기는 500,000,000바이트 미만이어야 합니다. 서비스의 5시간 미만 길이 제한과 실제 코덱 지원 여부는 로컬에서 검사하지 않으므로 서비스 오류가 반환될 수 있습니다.

음성 합성 출력은 서비스 기준 최대 10분으로 제한됩니다.

## 파일 및 오류 처리

- 입력 파일은 `FOUNDRY_MEDIA_INPUT_DIR`(기본값 `~/foundry-media/input`) 또는 `FOUNDRY_MEDIA_OUTPUT_DIR`(기본값 `~/foundry-media/output`) 안에 있어야 합니다.
- 경로를 정규화하고 심볼릭 링크(Symbolic link)와 Windows junction이 가리키는 실제 대상이 허용 폴더 안에 있는지 검증합니다.
- 이 검사는 OS 권한을 대체하는 샌드박스(Sandbox)가 아닙니다. 경로 검증과 파일 열기 사이에 다른 프로세스가 파일이나 링크를 바꾸는 경합 조건(Race condition)이 남을 수 있으므로, 허용 폴더의 쓰기 권한은 신뢰할 수 있는 사용자에게만 부여하십시오.
- HTTP 429 응답에 한해 총 최대 3회까지 시도합니다. `Retry-After` 대기 시간은 0~60초로 제한하며 취소 요청을 반영합니다. 결과가 불확실한 네트워크 오류와 HTTP 401/403 응답은 중복 생성과 과금을 방지하기 위해 자동으로 재시도하지 않습니다(`entra` 모드에서 HTTP 401을 받으면 해당 OAuth 스코프의 캐시된 토큰을 무효화해 다음 호출에서 새 토큰을 발급합니다).
- 서버는 5분이 넘게 걸리는 요청을 중단합니다. 그 전까지는 진행 상황을 요청한 클라이언트에 10초마다 진행 알림을 보내 클라이언트가 계속 기다리게 합니다. [클라이언트 요구 사항 및 타임아웃](copilot-setup.md#클라이언트-요구-사항-및-타임아웃)을 참고하십시오.
- 설정이 빠져 있으면 오류 메시지가 해당 설정의 이름을 알려 주고, `init`을 실행한 뒤 서버를 다시 시작하도록 안내합니다.
- 자동 HTTP 리디렉션은 비활성화되어 있으며, `download_video`만 리디렉션을 최대 5회까지 따라갑니다. 자격 증명 헤더(`Authorization`, `api-key`, `Ocp-Apim-Subscription-Key`)는 다른 호스트로 절대 보내지 않습니다. 서비스가 다른 호스트의 다운로드 URL을 반환한 경우에도 마찬가지입니다.
- 동영상은 스트리밍으로 디스크에 저장하면서 MP4 헤더를 검사합니다. 다운로드가 실패하거나 취소된 경우, 또는 파일이 올바르지 않은 경우에는 파일을 남기지 않습니다.
- `entra` 모드에서 MAI 이미지, fal 동영상, Azure Speech REST 호출은 `https://cognitiveservices.azure.com/.default` 스코프의 Microsoft Entra ID 토큰을 요청합니다. 서비스 및 인증 오류는 Bearer 토큰, API 키, 원시 CLI 출력, 원격 오류 본문을 노출하지 않고 정제된 점검 안내만 반환합니다.

## 검증 상태

CI는 x64와 ARM64 기반의 Windows, macOS, Linux에서 Native AOT 실행 파일로 API 키 및 Microsoft Entra ID 모드의 모의 MCP 통합 테스트를 실행합니다. NuGet 패키지, npm 패키지, 설치 스크립트로 설치한 서버에서도 같은 테스트를 반복합니다. 또한 같은 플랫폼에서 GitHub Copilot CLI, Claude Code, Codex, Gemini CLI에 [플러그인](plugin.md)을 로컬 복사본과 GitHub에서 각각 설치하고, 각 클라이언트가 서버를 시작하고 스킬을 찾는지 확인합니다. 이 검사에는 실제 모델을 사용하지 않습니다.

fal REST API는 2026-12-27에 `eastus2`의 실제 배포에서 MiniMax H3 Max Turbo, LTX 2.5 Fast, Kling v3 Pro로 확인했습니다. 작업 생성, 상태 조회, 결과 조회, MP4 다운로드가 API 키(`api-key` 헤더)와 Microsoft Entra ID에서 모두 동작했습니다. 2026-12-28에는 `azd` 템플릿으로 만든 리소스에서 동영상 도구 자체를 `entra` 모드로 실행해, MiniMax H3 Max Turbo로 텍스트에서, Kling v3 Pro로 이미지에서 동영상을 만들었습니다. LTX 2.5 Pro와 MiniMax H3 Max는 호출하지 않았습니다. 이 프리뷰 모델의 Microsoft 문서에는 Microsoft Entra ID 예제만 있으므로 API 키 지원은 바뀔 수 있습니다.

`edit_image`도 2026-12-28에 `MAI-Image-2.7`과 `entra` 모드로 실행해 확인했습니다.

2027-01-02에는 macOS ARM64에서 [플러그인](plugin.md)을 설치한 GitHub Copilot CLI로, 실제 모델이 8개 도구를 모두 `apikey` 모드로 실행했습니다. 음성 목록 조회, 음성 합성과 그 결과의 전사, `MAI-Image-2.7`을 사용한 이미지 생성과 편집, MiniMax H3 Max Turbo를 사용한 텍스트 기반 동영상 생성을 확인했습니다. 음성 도구의 엔드포인트가 같은 리소스에 있으므로 음성 도구에도 `FOUNDRY_API_KEY`를 사용했습니다.

그 밖의 실제 Azure 연동은 아직 검증하지 않았습니다. 특히 투명 배경 지원, `entra` 모드의 `generate_image`, Speech의 라이브 Microsoft Entra ID 인증(사용자 지정 하위 도메인 Speech TTS REST가 일반 `Authorization: Bearer <token>`을 허용하는지 또는 `SPEECH_RESOURCE_ID` 기반 `aad#<resourceId>#<token>`이 필요한지 포함)은 실제 리소스에서 확인해야 합니다.

### 참고

- [MAI 이미지 모델](https://learn.microsoft.com/azure/foundry/foundry-models/how-to/use-foundry-models-mai-image)
- [Microsoft Foundry의 fal 모델](https://learn.microsoft.com/azure/foundry/how-to/fal-ai-models/enable-fal-models)
- [Speech TTS REST API](https://learn.microsoft.com/azure/ai-services/speech-service/rest-text-to-speech)
- [빠른 전사 API](https://learn.microsoft.com/azure/ai-services/speech-service/fast-transcription-create)
- [Microsoft Entra ID로 Foundry 도구 요청 인증](https://learn.microsoft.com/azure/ai-services/authentication#authenticate-with-microsoft-entra-id)
- [Speech 리소스용 역할 기반 액세스 제어(RBAC)](https://learn.microsoft.com/azure/ai-services/speech-service/role-based-access-control)
