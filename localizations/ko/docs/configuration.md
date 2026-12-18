# 구성

## 환경 변수

### 이미지 API

| 변수 | 설명 |
|---|---|
| `FOUNDRY_ENDPOINT` | 이미지 API 엔드포인트입니다. 예: `https://<resource>.services.ai.azure.com` |
| `FOUNDRY_API_KEY` | 이미지 API 키입니다. `SPEECH_KEY`가 없으면 음성 API에도 사용합니다. |
| `MAI_IMAGE_DEPLOYMENT` | 이미지 모델 배포 이름입니다. 기본값은 `MAI-Image-2.7`입니다. |

### 음성 API

| 변수 | 설명 |
|---|---|
| `SPEECH_ENDPOINT` | Speech 리소스 엔드포인트입니다. 예: `https://<resource>.cognitiveservices.azure.com` |
| `SPEECH_REGION` | `SPEECH_ENDPOINT`가 없을 때 사용하는 Azure 지역입니다. 예: `koreacentral` |
| `SPEECH_KEY` | Speech API 키입니다. 생략하면 `FOUNDRY_API_KEY`를 사용합니다. |

### 파일 경로 및 설정

| 변수 | 설명 |
|---|---|
| `OUTPUT_DIR` | 출력 폴더의 절대 경로입니다. 기본값은 사용자 홈 디렉터리 아래의 `foundry-media-mcp-output`입니다. |
| `INPUT_ROOT` | 입력 파일에 추가로 허용할 폴더의 절대 경로입니다. 선택 사항입니다. |
| `FOUNDRY_MEDIA_MCP_ENV_FILE` | 읽을 `.env` 파일의 절대 경로입니다. 설정하면 기본 위치를 탐색하지 않습니다. 선택 사항입니다. |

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

### 출력 값을 `.env`에 연결

초기화된 `foundry-media-mcp-server` 폴더에서 비민감 출력을 조회합니다.

```bash
cd foundry-media-mcp-server
azd env get-values
```

`FOUNDRY_ENDPOINT`, `MAI_IMAGE_DEPLOYMENT`, `SPEECH_ENDPOINT`, `SPEECH_REGION` 값을 `.env`에 복사하거나 `foundry-media-mcp init`에 입력합니다.

Bicep 출력은 `FOUNDRY_API_KEY`를 **절대** 내보내지 않습니다. API 키 인증을 사용하려면 Azure 포털이나 Azure CLI(`azd env get-values`의 `AZURE_RESOURCE_GROUP`과 `AZURE_AI_ACCOUNT_NAME` 사용)로 키를 조회하십시오(`SPEECH_KEY`를 비워 두면 `FOUNDRY_API_KEY`를 재사용합니다).

```bash
az cognitiveservices account keys list --name <ai-account-name> --resource-group <resource-group>
```

`.azure/`와 `.env`는 로컬에만 보관하십시오(두 경로 모두 `.gitignore`에 포함되어 있습니다).

### 프리뷰, 승인 및 비용 안내

- `MAI-Image-2.7`은 SLA가 없는 프리뷰 모델이며, 프리뷰 버전은 시간이 지나면 은퇴할 수 있습니다. 마이그레이션 시 `MAI_IMAGE_MODEL_NAME`과 `MAI_IMAGE_MODEL_VERSION`을 업데이트하십시오.
- 기본 Neural TTS, 내장 보이스, 빠른 전사(Fast Transcription), Voice Live는 별도 승인 없이 사용할 수 있습니다. Custom Neural Voice, Personal Voice(인스턴트 보이스 클로닝), Custom TTS Avatar는 Microsoft [Limited Access](https://aka.ms/customneural) 승인이 필요합니다.
- Foundry(`S0`) 계정은 이미지나 음성 API를 호출할 때 종량제 Azure 요금이 발생합니다.

### 리소스 정리

프로비저닝한 리소스 그룹과 리소스를 삭제합니다.

```bash
azd down
```

같은 환경 이름을 곧바로 다시 사용하려면 `azd down --purge`를 실행해 일시 삭제된 Cognitive Services 계정을 완전히 제거하십시오.

## `.env` 파일

서버는 시작할 때 `.env` 파일을 한 번 읽어 비어 있거나 누락된 설정을 채우며, 비어 있지 않은 프로세스 환경 변수가 항상 우선합니다. 다음 순서로 탐색해 처음 발견한 파일 하나만 읽습니다.

1. `FOUNDRY_MEDIA_MCP_ENV_FILE`에 지정한 경로
2. 실행 파일과 같은 폴더의 `.env` (게시된 실행 파일에서 사용)
3. `src/FoundryMediaMcp/.env` (소스에서 빌드하거나 `dotnet run`으로 실행할 때 사용)

- `FOUNDRY_MEDIA_MCP_ENV_FILE`이 가리키는 파일이 없으면 표준 오류에 경고를 기록하고 `.env` 값 없이 시작합니다.
- 값 안의 `${VAR}` 참조는 확장하지 않고 그대로 사용합니다.

### `init`을 통한 대화형 설정

대화형 터미널에서 `foundry-media-mcp init`을 실행해 `.env`를 만들거나 수정합니다(파이프와 입출력 리디렉션은 지원하지 않습니다). 명령 예시는 [빠른 시작](../README.md#빠른-시작) 또는 [Copilot 설정](copilot-setup.md#소스에서-빌드-및-게시)을 참고하십시오. 수동으로 설정하려면 [`.env.example`](../../../src/FoundryMediaMcp/.env.example)을 프로젝트 폴더나 게시된 실행 파일 폴더에 `.env`로 복사합니다.

- **대상 파일**: 위 탐색 순서에서 처음 발견한 기존 파일을 수정합니다. 파일이 없으면 게시 바이너리는 실행 파일 폴더에, 소스 빌드와 `dotnet run`은 프로젝트 폴더에 `.env`를 생성합니다. `FOUNDRY_MEDIA_MCP_ENV_FILE`을 설정하면 파일이 아직 없더라도 해당 절대 경로에 저장하며, 부모 폴더는 미리 존재해야 합니다.
- **프롬프트와 저장**: 각 프롬프트에는 `(Enter: keep, !clear: clear)`가 표시됩니다. 이미지와 음성 중 필요한 항목만 설정할 수 있습니다. 비밀 키(기존 값과 새 입력 모두)는 화면에 표시하지 않으며, 프로세스 환경 변수는 파일에 복사하지 않습니다. 마지막 확인 프롬프트에 `y` 또는 `yes`를 입력해야 저장됩니다(기본값은 저장하지 않으며, Escape·Ctrl+C·EOF로 취소할 수 있습니다).
- **구문과 검증**: 기존 주석과 다른 변수는 유지하지만, 여러 줄 값이나 `export`처럼 지원하지 않는 구문이 있으면 파일을 수정하지 않고 오류를 반환합니다. 줄바꿈·제어 문자·앞뒤 공백(읽기 시 제거)이 포함되어 있거나 서버가 동일한 값으로 다시 읽을 수 없는 입력은 거부되므로 다시 입력해야 합니다.

### 보안 및 파일 권한

- **원자적 쓰기**: 저장 시 같은 폴더의 임시 파일에 기록한 뒤 `.env`를 원자적(Atomic)으로 교체합니다. Linux/macOS에서는 임시 파일과 최종 파일 모두 권한을 `600`으로 제한합니다.
- **경로 안전성**: 심볼릭 링크(Symbolic link)나 junction이 포함된 저장 경로는 거부합니다. 다른 프로세스의 동시 경로 변경을 막기 위해 설정 폴더의 쓰기 권한도 신뢰할 수 있는 사용자로 제한하십시오.
- **평문 키 보호**: `.env`는 `.gitignore`에 포함되어 있으며 키를 평문으로 저장합니다. 파일 접근 권한을 제한하고, 공유하거나 소스 코드·공유 설정 파일에 키를 넣지 말며, 로컬 자격 증명이 안전하게 보호되는지 확인하십시오.
- **전송 보안**: 서버는 Foundry 및 Speech 서비스에 HTTPS로 연결합니다. HTTP는 로컬 모의 테스트의 루프백(Loopback) 주소에만 허용합니다.
- **로그 기록**: 서버 기본 로그에는 키, 프롬프트, 음성 내용, 원격 오류 본문을 기록하지 않습니다.
