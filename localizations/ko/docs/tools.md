# 도구와 동작

## 도구

| 도구 | 입력과 결과 |
|---|---|
| `generate_image` | 프롬프트로 PNG 이미지를 생성합니다. 기본 크기는 1024×1024이며 각 변의 최소 크기는 768입니다. `transparentBackground`는 배포된 모델이 지원해야 합니다. |
| `edit_image` | PNG 또는 JPEG 파일 1~5개와 편집 지시를 받아 결과 PNG를 저장합니다. |
| `text_to_speech` | 텍스트를 오디오 파일로 합성합니다. 기본 음성은 `ko-KR-SunHiNeural`, 기본 형식은 `Mp3`입니다. `Wav` 출력도 지원하며, 말하기 스타일과 속도를 선택적으로 지정할 수 있습니다. |
| `list_voices` | 지역에서 사용할 수 있는 음성을 로케일(Locale)별로 조회합니다. 기본 로케일은 `ko-KR`입니다. |
| `speech_to_text` | 로컬 오디오 파일을 빠른 전사(Fast Transcription) API로 전송하고 전사된 텍스트를 반환합니다. 기본 로케일은 `ko-KR`입니다. |

이미지나 음성을 생성하면 저장된 파일의 절대 경로를 반환합니다. 이미지의 경우 `includePreview`를 명시적으로 `true`로 설정하면 이미지도 인라인으로 함께 반환합니다. 파일 이름이 기존 파일과 겹치면 기존 파일을 덮어쓰지 않고 숫자 접미사를 붙여 새 파일로 저장합니다.

전사는 `.wav`, `.mp3`, `.ogg`, `.opus`, `.spx`, `.flac`, `.wma`, `.aac`, `.amr`, `.webm` 확장자를 허용합니다. 파일 크기는 500,000,000바이트 미만이어야 합니다. 서비스의 5시간 미만 길이 제한과 실제 코덱 지원 여부는 로컬에서 검사하지 않으므로 서비스 오류가 반환될 수 있습니다.

음성 합성 출력은 서비스 기준 최대 10분으로 제한됩니다.

## 파일 및 오류 처리

- 입력 파일은 `OUTPUT_DIR` 또는 명시적으로 설정한 `INPUT_ROOT` 안에 있어야 합니다. `INPUT_ROOT`를 설정하지 않으면 출력 폴더만 허용합니다.
- 경로를 정규화하고 심볼릭 링크(Symbolic link)와 Windows junction이 가리키는 실제 대상이 허용 폴더 안에 있는지 검증합니다.
- 이 검사는 OS 권한을 대체하는 샌드박스(Sandbox)가 아닙니다. 경로 검증과 파일 열기 사이에 다른 프로세스가 파일이나 링크를 바꾸는 경합 조건(Race condition)이 남을 수 있으므로, 허용 폴더의 쓰기 권한은 신뢰할 수 있는 사용자에게만 부여하십시오.
- HTTP 429 응답에 한해 총 최대 3회까지 시도합니다. `Retry-After` 대기 시간은 0~60초로 제한하며 취소 요청을 반영합니다. 결과가 불확실한 네트워크 오류와 HTTP 401/403 응답은 중복 생성과 과금을 방지하기 위해 자동으로 재시도하지 않습니다(`entra` 모드에서 HTTP 401을 받으면 해당 OAuth 스코프의 캐시된 토큰을 무효화해 다음 호출에서 새 토큰을 발급합니다).
- 자동 HTTP 리디렉션은 기본적으로 비활성화되어 있으며, 자격 증명 헤더(`Authorization`, `api-key`, `Ocp-Apim-Subscription-Key`)는 다른 호스트로 절대 전달하지 않습니다.
- `entra` 모드에서 MAI 이미지와 Azure Speech REST 호출은 `https://cognitiveservices.azure.com/.default` 스코프의 Microsoft Entra ID 토큰을 요청합니다. 서비스 및 인증 오류는 Bearer 토큰, API 키, 원시 CLI 출력, 원격 오류 본문을 노출하지 않고 정제된 점검 안내만 반환합니다.

## 검증 상태

Windows x64에서는 게시한 Native AOT 실행 파일로 API 키 및 Microsoft Entra ID 모드의 모의 MCP 통합 테스트를 수행했으며, CI에서 Windows x64, Linux x64, macOS ARM64 빌드와 테스트를 실행합니다. macOS ARM64 Native AOT 바이너리는 CI 릴리스 워크플로에서 게시 및 검증합니다.

실제 Azure 연동은 아직 검증하지 않았습니다. 특히 이미지 요청 페이로드(Payload) 형식, 투명 배경 지원, multipart 필드, 음성 목록 조회, Foundry 키의 Speech 재사용 가능 여부 및 라이브 Microsoft Entra ID 인증(사용자 지정 하위 도메인 Speech TTS REST가 일반 `Authorization: Bearer <token>`을 허용하는지 또는 `SPEECH_RESOURCE_ID` 기반 `aad#<resourceId>#<token>`이 필요한지 포함)은 실제 리소스에서 확인해야 합니다.

### 참고

- [MAI 이미지 모델](https://learn.microsoft.com/azure/foundry/foundry-models/how-to/use-foundry-models-mai-image)
- [Speech TTS REST API](https://learn.microsoft.com/azure/ai-services/speech-service/rest-text-to-speech)
- [빠른 전사 API](https://learn.microsoft.com/azure/ai-services/speech-service/fast-transcription-create)
- [Microsoft Entra ID로 Foundry 도구 요청 인증](https://learn.microsoft.com/azure/ai-services/authentication#authenticate-with-microsoft-entra-id)
- [Speech 리소스용 역할 기반 액세스 제어(RBAC)](https://learn.microsoft.com/azure/ai-services/speech-service/role-based-access-control)
