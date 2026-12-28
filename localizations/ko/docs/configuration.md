# 구성

## 환경 변수

### 인증

| 변수 | 설명 |
|---|---|
| `FOUNDRY_AUTH_MODE` | 인증 모드입니다. `apikey`(기본값) 또는 `entra`(Microsoft Entra ID passwordless)를 지정합니다. |
| `AZURE_TENANT_ID` | `entra` 모드에서 CLI 자격 증명에 전달할 선택적 Microsoft Entra 테넌트 ID 또는 도메인입니다(프로세스 환경 변수로 설정하면 `EnvironmentCredential`에서도 사용). |

### 이미지 API

| 변수 | 설명 |
|---|---|
| `FOUNDRY_ENDPOINT` | 이미지 API 엔드포인트입니다. `VIDEO_ENDPOINT`가 없으면 동영상 API에도 사용합니다. 예: `https://<resource>.services.ai.azure.com` |
| `FOUNDRY_API_KEY` | 이미지 API 키입니다(`apikey` 모드). `SPEECH_KEY`가 없으면 음성 API에도 사용하고, `VIDEO_ENDPOINT`와 `VIDEO_KEY`가 모두 없으면 동영상 API에도 사용합니다. `FOUNDRY_AUTH_MODE=entra`일 때는 사용하지 않습니다. |
| `MAI_IMAGE_DEPLOYMENT` | 이미지 모델 배포 이름입니다. 기본값은 `MAI-Image-2.7`입니다. |

### 동영상 API

| 변수 | 설명 |
|---|---|
| `VIDEO_ENDPOINT` | fal 모델을 배포한 Foundry 리소스의 엔드포인트입니다. 기본값은 `FOUNDRY_ENDPOINT`입니다. 예: `https://<resource>.services.ai.azure.com` |
| `VIDEO_KEY` | 동영상 API 키입니다(`apikey` 모드). `FOUNDRY_API_KEY`가 다른 리소스로 전송되지 않도록 `VIDEO_ENDPOINT`를 설정하면 반드시 함께 설정해야 합니다. 그 외에는 생략하면 `FOUNDRY_API_KEY`를 사용합니다. `FOUNDRY_AUTH_MODE=entra`일 때는 사용하지 않습니다. |
| `FAL_KLING_V3_PRO_DEPLOYMENT` | Kling v3 Pro 배포 이름입니다. 기본값은 `Fal-Kling-V3-Pro`입니다. |
| `FAL_LTX_2_5_FAST_DEPLOYMENT` | LTX 2.5 Fast 배포 이름입니다. 기본값은 `Fal-LTX-2.5-Fast`입니다. |
| `FAL_LTX_2_5_PRO_DEPLOYMENT` | LTX 2.5 Pro 배포 이름입니다. 기본값은 `Fal-LTX-2.5-Pro`입니다. |
| `FAL_MINIMAX_H3_MAX_DEPLOYMENT` | MiniMax H3 Max 배포 이름입니다. 기본값은 `Fal-MiniMax-H3-Max`입니다. |
| `FAL_MINIMAX_H3_MAX_TURBO_DEPLOYMENT` | MiniMax H3 Max Turbo 배포 이름입니다. 기본값은 `Fal-MiniMax-H3-Max-Turbo`입니다. |

동영상 도구를 사용하기 전에 다음을 준비하십시오.

- [fal 서비스 약관](https://fal.ai/legal)을 검토하십시오. 이 프리뷰 모델은 fal이 Microsoft 외부에서 운영하므로 프롬프트와 입력 이미지가 Microsoft 외부로 전송되며, Microsoft 고객 계약이 적용되지 않습니다. 모델을 배포하면 조직을 대신해 약관에 동의하게 됩니다.
- 구독의 Owner 또는 Contributor 권한으로 `Fal.EnableDeploy` 프리뷰 기능을 등록하십시오. 등록에는 최대 30분이 걸릴 수 있습니다.
- [`azd`](#fal-동영상-모델-배포)나 Foundry 포털에서 사용할 모델을 배포하십시오. 호출할 모델만 배포하면 됩니다. 자세한 내용은 [Microsoft Foundry의 fal 모델](https://learn.microsoft.com/azure/foundry/how-to/fal-ai-models/enable-fal-models)을 참고하십시오.

### 음성 API

| 변수 | 설명 |
|---|---|
| `SPEECH_ENDPOINT` | Speech 사용자 지정 하위 도메인 엔드포인트입니다. `FOUNDRY_AUTH_MODE=entra`일 때 필수입니다. 예: `https://<resource>.cognitiveservices.azure.com` |
| `SPEECH_REGION` | `SPEECH_ENDPOINT`가 없을 때 사용하는 Azure 지역입니다(`apikey` 모드 전용). `FOUNDRY_AUTH_MODE=entra`일 때는 단독으로 사용할 수 없습니다. 예: `koreacentral` |
| `SPEECH_KEY` | Speech API 키입니다(`apikey` 모드). 생략하면 `FOUNDRY_API_KEY`를 사용하며, `FOUNDRY_AUTH_MODE=entra`일 때는 사용하지 않습니다. |
| `SPEECH_RESOURCE_ID` | `entra` 모드에서 Speech TTS의 `aad#<resourceId>#<token>` Bearer 형식이 필요할 때 설정하는 선택적 Azure Cognitive Services 계정 ARM 리소스 ID입니다. 예: `/subscriptions/<id>/resourceGroups/<rg>/providers/Microsoft.CognitiveServices/accounts/<name>` |

### 파일 경로 및 설정

| 변수 | 설명 |
|---|---|
| `FOUNDRY_MEDIA_OUTPUT_DIR` | 출력 폴더의 절대 경로 또는 [홈 디렉터리 표현](#홈-디렉터리-표현)으로 시작하는 경로입니다. 기본값은 `~/foundry-media/output`입니다. |
| `FOUNDRY_MEDIA_INPUT_DIR` | `FOUNDRY_MEDIA_OUTPUT_DIR`과 함께 입력 파일을 읽을 수 있는 폴더입니다. `FOUNDRY_MEDIA_OUTPUT_DIR`과 같은 형식의 경로를 사용할 수 있습니다. 기본값은 `~/foundry-media/input`입니다. |
| `FOUNDRY_MEDIA_ENV_FILE` | 읽을 `.env` 파일의 절대 경로입니다. 설정하면 기본 위치를 탐색하지 않습니다. 선택 사항입니다. |

입력 파일을 사용하면 Azure나 fal로 전송되므로, `FOUNDRY_MEDIA_INPUT_DIR`에는 홈 디렉터리처럼 넓은 범위 대신 전용 폴더를 지정하십시오.

#### 홈 디렉터리 표현

`FOUNDRY_MEDIA_OUTPUT_DIR`과 `FOUNDRY_MEDIA_INPUT_DIR`은 `~`, `$HOME`, `${HOME}`, `%USERPROFILE%`, `$env:USERPROFILE`로 시작할 수 있습니다(예: `~/videos`). 어떤 운영체제에서든 모두 사용할 수 있으며, 홈 디렉터리의 절대 경로로 바뀝니다. 그 밖의 변수, `~name` 형식, 상대 경로는 지원하지 않습니다.

## Microsoft Entra ID (Passwordless) 인증

평문 API 키 대신 Microsoft Entra ID(`Authorization: Bearer <token>`)로 인증하려면 `FOUNDRY_AUTH_MODE=entra`를 설정합니다. Azure 리소스에 `disableLocalAuth: true`가 적용된 환경에서도 동작합니다.

### 자격 증명 체인

서버가 `stdio`로 실행되므로 브라우저 팝업이 없는 경량 비대화형 `ChainedTokenCredential`을 다음 순서로 시도합니다.

1. **`EnvironmentCredential`**: 프로세스 환경 변수(`AZURE_TENANT_ID`, `AZURE_CLIENT_ID`, `AZURE_CLIENT_SECRET` 또는 `AZURE_CLIENT_CERTIFICATE_PATH`)의 서비스 주체 자격 증명을 사용합니다.
2. **`AzureCliCredential`**: 활성화된 `az login` 세션을 사용합니다(`AZURE_TENANT_ID` 설정 시 반영).
3. **`AzureDeveloperCliCredential`**: 활성화된 `azd auth login` 세션을 사용합니다(`AZURE_TENANT_ID` 설정 시 반영).

토큰은 OAuth 스코프별(MAI 이미지, fal 동영상 및 Azure Speech REST API는 `https://cognitiveservices.azure.com/.default`)로 메모리에 캐시되며 만료 전에 자동으로 갱신됩니다.

### RBAC 사전 요구 사항

로그인한 사용자 또는 서비스 주체에 대상 Microsoft Foundry / Cognitive Services 계정의 다음 Azure 데이터 플레인 역할을 부여해야 합니다(`AZURE_PRINCIPAL_ID`가 설정된 경우 `azd up`이 세 역할을 자동으로 할당합니다).

- **Foundry User** (구 **Azure AI User**, `53ca6127-db72-4b80-b1b0-d745d6d5456d`)
- **Cognitive Services User** (`a97b65f3-24c7-4388-baec-2e87135dc908`)
- **Cognitive Services Speech User** (`f2dc8367-1007-4938-bd23-fe263f013447`)

동영상 도구에는 **Foundry User** 역할만 필요합니다. `VIDEO_ENDPOINT`가 별도 리소스를 가리키면 그 리소스에도 이 역할을 부여하십시오.

### Speech 사용자 지정 하위 도메인 및 `SPEECH_RESOURCE_ID`

- Speech API에서 Microsoft Entra ID를 사용하려면 `SPEECH_ENDPOINT`에 사용자 지정 하위 도메인 엔드포인트(예: `https://<resource>.cognitiveservices.azure.com`)를 반드시 설정해야 합니다. `entra` 모드에서 `SPEECH_REGION`만 설정하거나 지역 호스트(`*.api.cognitive.microsoft.com`, `*.tts.speech.microsoft.com`, `*.stt.speech.microsoft.com`)를 입력하면 오류를 반환합니다.
- 빠른 전사(`speech_to_text`)와 MAI 이미지 도구는 항상 `Authorization: Bearer <token>`을 전송합니다.
- Speech TTS(`text_to_speech`, `list_voices`)는 기본적으로 `Authorization: Bearer <token>`을 전송합니다. 사용 중인 Speech TTS 리소스가 Azure Speech REST 문서의 `aad#` 복합 토큰 형식을 요구하는 경우 `SPEECH_RESOURCE_ID`에 계정의 ARM 리소스 ID를 설정하면 TTS 요청에 `Authorization: Bearer aad#<resourceId>#<token>`을 전송합니다.

## `azd`로 Azure 리소스 프로비저닝

[Azure Developer CLI (`azd`)](https://learn.microsoft.com/azure/developer/azure-developer-cli/)와 `azure.yaml`, `infra/` 아래의 Bicep 템플릿으로 필요한 Azure 리소스를 프로비저닝합니다. MCP 서버는 로컬 `stdio`로 실행되므로 `azd up`(또는 `azd provision`)은 인프라만 생성하며 Azure 호스팅 서비스는 배포하지 않습니다.

### 사전 준비

- **유료 Azure 구독** (MAI 이미지 모델은 무료 티어 0에서 RPM 쿼터가 `0`입니다)
- 대상 구독 또는 리소스 그룹의 **Owner** 또는 **User Access Administrator** 역할 (데이터 플레인 RBAC 할당 생성에 필요)
- [Azure Developer CLI (`azd`)](https://learn.microsoft.com/azure/developer/azure-developer-cli/install-azd) 및 [Azure CLI (`az`)](https://learn.microsoft.com/cli/azure/install-azure-cli)

### 프로비저닝되는 리소스

`azd up`은 `rg-<environmentName>`(`AZURE_LOCATION`)에 다음 리소스를 생성합니다.

- **Microsoft Foundry 계정** (`Microsoft.CognitiveServices/accounts`, `kind: 'AIServices'`, `S0`, `allowProjectManagement: true`, 사용자 지정 하위 도메인, 시스템 할당 관리 ID(System-assigned managed identity)): MAI 이미지 API와 Azure Speech API를 함께 제공합니다.
- **기본 Foundry 프로젝트** (`Microsoft.CognitiveServices/accounts/projects`, 시스템 할당 관리 ID): 계정에 **Foundry User** 역할이 부여됩니다.
- **이미지 모델 배포** (`Microsoft.CognitiveServices/accounts/deployments`): `MAI-Image-2.7` (`format: 'Microsoft'`, `version: '2026-11-02'`, `GlobalStandard`, 용량 `1`)
- **`AZURE_PRINCIPAL_ID`용 데이터 플레인 RBAC**: **Foundry User** (`53ca6127-db72-4b80-b1b0-d745d6d5456d`), **Cognitive Services User** (`a97b65f3-24c7-4388-baec-2e87135dc908`), **Cognitive Services Speech User** (`f2dc8367-1007-4938-bd23-fe263f013447`)

`DEPLOY_FAL_VIDEO=true`로 설정하면 `eastus2`에 두 번째 Foundry 계정과 프로젝트, fal 동영상 모델 5개도 생성합니다. [fal 동영상 모델 배포](#fal-동영상-모델-배포)를 참고하십시오.

### 지원 지역

`AZURE_LOCATION`은 `MAI-Image-2.7`, Neural TTS, 빠른 전사(Fast Transcription)를 모두 지원하는 `eastus`, `swedencentral`, `westeurope`, `westus`로 제한됩니다. 구독 내 모델 가용 여부는 `az cognitiveservices model list --location <region>`으로 확인하십시오.

### 프로비저닝 및 파라미터 조정

기본값으로 초기화와 프로비저닝을 한 번에 실행합니다.

```bash
azd auth login
azd init --template justinyoo/foundry-media-mcp-server --up
```

프로비저닝 전에 파라미터를 조정하려면 `--up` 없이 초기화한 뒤 `azd env set`으로 변수를 지정하고 `azd up`을 실행합니다.

```bash
azd init --template justinyoo/foundry-media-mcp-server
cd foundry-media-mcp-server
azd env set MAI_IMAGE_MODEL_NAME MAI-Image-2.7-Flash
azd up
```

사용 가능한 `azd` 환경 변수는 다음과 같습니다.

| `azd` 환경 변수 | 기본값 | 설명 |
|---|---|---|
| `MAI_IMAGE_DEPLOYMENT` | `MAI-Image-2.7` | 이미지 모델 배포 이름 |
| `MAI_IMAGE_MODEL_FORMAT` | `Microsoft` | 모델 카탈로그 공급자 포맷 |
| `MAI_IMAGE_MODEL_NAME` | `MAI-Image-2.7` | 카탈로그 모델 이름 (예: `MAI-Image-2.7-Flash` 또는 `MAI-Image-2.6`) |
| `MAI_IMAGE_MODEL_VERSION` | `2026-11-02` | 카탈로그 모델 버전 (예: `MAI-Image-2.6`의 경우 `2026-07-31`) |
| `MAI_IMAGE_SKU_NAME` | `GlobalStandard` | 모델 배포 SKU 이름 |
| `MAI_IMAGE_CAPACITY` | `1` | 모델 배포 용량 단위 |
| `DISABLE_LOCAL_AUTH` | `false` | `true`로 설정하면 API 키 인증을 비활성화하고 Microsoft Entra ID 인증만 허용 |
| `AZURE_PRINCIPAL_TYPE` | `User` | `AZURE_PRINCIPAL_ID` RBAC 할당 주체 유형 (`User` 또는 `ServicePrincipal`) |
| `DEPLOY_FAL_VIDEO` | `false` | `true`로 설정하면 fal 동영상 모델을 배포한 별도 Foundry 계정을 생성 |
| `AZURE_VIDEO_LOCATION` | `eastus2` | fal 동영상 계정의 지역. 다섯 모델을 모두 제공하는 `eastus2`만 허용 |

### fal 동영상 모델 배포

이미지와 음성 모델을 지원하는 지역 대부분에서는 fal 모델을 제공하지 않으므로, 템플릿은 fal 모델을 별도 Foundry 계정에 배포합니다. 먼저 [동영상 API](#동영상-api)의 준비 사항을 검토하십시오. 이 모델을 배포하면 조직을 대신해 [fal 서비스 약관](https://fal.ai/legal)에 동의하게 됩니다. 프리뷰 기능은 템플릿이 등록하지 않으므로 직접 등록해야 합니다.

```bash
az feature register --namespace Microsoft.CognitiveServices --name Fal.EnableDeploy
az feature show --namespace Microsoft.CognitiveServices --name Fal.EnableDeploy --query properties.state
```

상태가 `Registered`로 바뀌면 옵션을 켜고 프로비저닝합니다.

```bash
azd env set DEPLOY_FAL_VIDEO true
azd up
```

각 모델은 기본 이름과 용량 `2`(분당 요청 2회)로 배포됩니다. 요금은 생성한 동영상만큼 발생합니다. `DEPLOY_FAL_VIDEO`를 다시 `false`로 바꾸어도 이미 만든 리소스는 삭제되지 않습니다.

### 출력 값을 `.env`에 연결

초기화된 `foundry-media-mcp-server` 폴더에서 `foundry-media init`을 실행하십시오. 현재 `azd` 환경의 비민감 출력을 읽어 기본값으로 보여 줍니다. 자세한 내용은 [`init`을 통한 대화형 설정](#init을-통한-대화형-설정)을 참고하십시오.

값을 직접 복사하려면 다음 명령으로 조회합니다.

```bash
cd foundry-media-mcp-server
azd env get-values
```

- **Microsoft Entra ID passwordless 인증(`FOUNDRY_AUTH_MODE=entra`)**: `AZURE_TENANT_ID`, `FOUNDRY_ENDPOINT`, `MAI_IMAGE_DEPLOYMENT`, `SPEECH_ENDPOINT`, 그리고 필요 시 `SPEECH_RESOURCE_ID`와 `VIDEO_ENDPOINT`를 `.env`에 복사하거나 `foundry-media init`에 입력합니다. API 키는 필요하지 않으며, `azd up` 전에 `azd env set DISABLE_LOCAL_AUTH true`로 로컬 키 인증을 비활성화해 프로비저닝할 수 있습니다. 실행 전 `azd auth login` 또는 `az login`으로 로그인되어 있어야 합니다.
- **API 키 인증(`FOUNDRY_AUTH_MODE=apikey`, 기본값)**: `FOUNDRY_ENDPOINT`, `MAI_IMAGE_DEPLOYMENT`, `SPEECH_ENDPOINT`, `SPEECH_REGION` 값을 `.env`에 복사하거나 `foundry-media init`에 입력합니다. Bicep 출력은 `FOUNDRY_API_KEY`를 **절대** 내보내지 않으므로, Azure 포털이나 Azure CLI(`azd env get-values`의 `AZURE_RESOURCE_GROUP`과 `AZURE_AI_ACCOUNT_NAME` 사용)로 키를 조회하십시오(`SPEECH_KEY`를 비워 두면 `FOUNDRY_API_KEY`를 재사용합니다). fal 모델을 배포했다면 `VIDEO_ENDPOINT`도 복사하고, `AZURE_AI_VIDEO_ACCOUNT_NAME` 계정의 키를 `VIDEO_KEY`에 설정하십시오.

```bash
az cognitiveservices account keys list --name <ai-account-name> --resource-group <resource-group>
```

`.azure/`와 `.env`는 로컬에만 보관하십시오(두 경로 모두 `.gitignore`에 포함되어 있습니다).

### 프리뷰, 승인 및 비용 안내

- `MAI-Image-2.7`은 SLA가 없는 프리뷰 모델이며, 프리뷰 버전은 시간이 지나면 은퇴할 수 있습니다. 마이그레이션 시 `MAI_IMAGE_MODEL_NAME`과 `MAI_IMAGE_MODEL_VERSION`을 업데이트하십시오.
- 기본 Neural TTS, 내장 보이스, 빠른 전사(Fast Transcription), Voice Live는 별도 승인 없이 사용할 수 있습니다. Custom Neural Voice, Personal Voice(인스턴트 보이스 클로닝), Custom TTS Avatar는 Microsoft [Limited Access](https://aka.ms/customneural) 승인이 필요합니다.
- Foundry(`S0`) 계정은 이미지, 동영상, 음성 API를 호출할 때 종량제 Azure 요금이 발생합니다.

### 리소스 정리

프로비저닝한 리소스 그룹과 리소스를 삭제합니다.

```bash
azd down
```

같은 환경 이름을 곧바로 다시 사용하려면 `azd down --purge`를 실행해 일시 삭제된 Cognitive Services 계정을 완전히 제거하십시오.

## `.env` 파일

서버는 시작할 때 `.env` 파일을 한 번 읽어 비어 있거나 누락된 설정을 채우며, 비어 있지 않은 프로세스 환경 변수가 항상 우선합니다. 다음 순서로 탐색해 처음 발견한 파일 하나만 읽습니다.

1. `FOUNDRY_MEDIA_ENV_FILE`에 지정한 경로
2. `~/.foundry-media/.env` (`init`이 설정을 저장하는 위치)
3. 실행 파일과 같은 폴더의 `.env`
4. `src/FoundryMediaMcp/.env` (소스에서 빌드하거나 `dotnet run`으로 실행할 때 사용)

- `FOUNDRY_MEDIA_ENV_FILE`이 가리키는 파일이 없으면 표준 오류에 경고를 기록하고 `.env` 값 없이 시작합니다.
- 값 안의 `${VAR}` 참조는 확장하지 않고 그대로 사용합니다. 단, `FOUNDRY_MEDIA_OUTPUT_DIR`과 `FOUNDRY_MEDIA_INPUT_DIR`의 맨 앞에 있는 [홈 디렉터리 표현](#홈-디렉터리-표현)은 절대 경로로 바꿉니다.

### `init`을 통한 대화형 설정

대화형 터미널에서 `foundry-media init`을 실행해 `.env`를 만들거나 수정합니다(파이프와 입출력 리디렉션은 지원하지 않습니다). npm 패키지에서는 `npx -y foundry-media init`, NuGet 패키지에서는 `dnx foundry-media --prerelease --yes init`을 실행합니다. 명령 예시는 [빠른 시작](../README.md#빠른-시작) 또는 [Copilot 설정](copilot-setup.md#소스에서-빌드-및-게시)을 참고하십시오. 수동으로 설정하려면 [`.env.example`](../../../src/FoundryMediaMcp/.env.example)을 `~/.foundry-media/.env`로 복사합니다.

- **대상 파일**: `~/.foundry-media/.env`를 만들거나 수정합니다. `FOUNDRY_MEDIA_ENV_FILE`을 설정하면 파일이 아직 없더라도 해당 절대 경로에 저장하며, 부모 폴더는 미리 존재해야 합니다.
- **`azd` 기본값**: `init`은 현재 폴더에서 `azd env get-values`를 실행해 `AZURE_TENANT_ID`, `FOUNDRY_ENDPOINT`, `MAI_IMAGE_DEPLOYMENT`, `SPEECH_ENDPOINT`, `SPEECH_REGION`, `SPEECH_RESOURCE_ID`, `VIDEO_ENDPOINT` 값을 기본값으로 보여 줍니다. `.env`에 이미 저장된 값은 유지하며, `azd` 값과 다른 항목이 있으면 `azd` 값으로 바꿀지 한 번 물어봅니다. `DISABLE_LOCAL_AUTH`가 `true`이면 인증 모드의 기본값은 `entra`입니다. API 키는 `azd`에서 읽지 않습니다. `azd`가 설치되어 있지 않거나 현재 폴더에 환경이 없으면 이 기본값 없이 계속합니다.
- **프롬프트와 저장**: `init`은 먼저 `FOUNDRY_AUTH_MODE`(`apikey` 또는 `entra`, 빈 값은 `apikey`)를 입력받은 뒤 선택한 모드에 필요한 항목만 표시합니다(`entra` 모드에서는 API 키와 `SPEECH_REGION` 프롬프트를 생략). 각 프롬프트에는 현재 값이나 제안하는 값과 `(Enter: keep, !clear: clear)`가 표시됩니다. 이미지, 동영상, 음성 중 필요한 항목만 설정할 수 있습니다. fal 배포 이름은 입력받지 않으므로 기본값과 다르면 파일에 직접 추가하십시오. 비밀 키(기존 값과 새 입력 모두)는 화면에 표시하지 않으며, 프로세스 환경 변수는 파일에 복사하지 않습니다. 마지막 확인 프롬프트에 `y` 또는 `yes`를 입력해야 저장됩니다(기본값은 저장하지 않으며, Escape·Ctrl+C·EOF로 취소할 수 있습니다).
- **폴더**: `init`은 `FOUNDRY_MEDIA_OUTPUT_DIR`의 기본값으로 `~/foundry-media/output`을, `FOUNDRY_MEDIA_INPUT_DIR`의 기본값으로 `~/foundry-media/input`을 보여 줍니다. 두 값은 절대 경로로 바꾸어 저장하고, 저장한 뒤에는 없는 폴더를 만듭니다. 경로가 올바르지 않으면 다시 입력받습니다.
- **구문과 검증**: 기존 주석과 다른 변수는 유지하지만, 여러 줄 값이나 `export`처럼 지원하지 않는 구문이 있으면 파일을 수정하지 않고 오류를 반환합니다. 줄바꿈·제어 문자·앞뒤 공백(읽기 시 제거)이 포함되어 있거나 서버가 동일한 값으로 다시 읽을 수 없는 입력은 거부되므로 다시 입력해야 합니다.

### 보안 및 파일 권한

- **원자적 쓰기**: 저장 시 같은 폴더의 임시 파일에 기록한 뒤 `.env`를 원자적(Atomic)으로 교체합니다. Linux/macOS에서는 임시 파일과 최종 파일 모두 권한을 `600`으로 제한합니다.
- **경로 안전성**: 심볼릭 링크(Symbolic link)나 junction이 포함된 저장 경로는 거부합니다. 다른 프로세스의 동시 경로 변경을 막기 위해 설정 폴더의 쓰기 권한도 신뢰할 수 있는 사용자로 제한하십시오.
- **평문 키 보호**: `.env`는 `.gitignore`에 포함되어 있으며 `apikey` 모드에서는 API 키를 평문으로 저장합니다. 로컬 정적 키를 보관하지 않으려면 `FOUNDRY_AUTH_MODE=entra` 사용을 권장합니다. 파일 접근 권한을 제한하고, `.env`를 공유하거나 소스 코드·공유 설정 파일에 키를 넣지 말며, 로컬 자격 증명이 안전하게 보호되는지 확인하십시오.
- **전송 보안**: 서버는 Foundry 및 Speech 서비스에 HTTPS로 연결합니다. HTTP는 로컬 모의 테스트의 루프백(Loopback) 주소에만 허용합니다. 자동 HTTP 리디렉션은 비활성화(`AllowAutoRedirect = false`)되어 있습니다. 동영상을 다운로드할 때는 리디렉션을 최대 5회까지 따라가며, 다른 호스트로 이동하는 즉시 `Authorization`, `api-key`, `Ocp-Apim-Subscription-Key` 헤더를 제거합니다.
- **로그 기록**: 서버 기본 로그와 MCP 오류 메시지에는 API 키, Bearer 토큰, 프롬프트, 음성 내용, 원시 CLI 자격 증명 출력, 원격 오류 본문을 기록하지 않습니다.
