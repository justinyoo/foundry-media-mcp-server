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
| `INPUT_ROOT` | 입력 파일을 추가로 읽을 수 있는 폴더의 절대 경로입니다. 선택 사항입니다. |
| `FOUNDRY_MEDIA_MCP_ENV_FILE` | 읽을 `.env` 파일의 절대 경로입니다. 설정하면 기본 위치를 탐색하지 않습니다. 선택 사항입니다. |

## `azd`로 Azure 리소스 프로비저닝

이 저장소는 [Azure Developer CLI (`azd`)](https://learn.microsoft.com/azure/developer/azure-developer-cli/)로 필요한 Azure 리소스를 프로비저닝할 수 있도록 `azure.yaml`과 `infra/` 아래의 모듈형 Bicep 템플릿을 제공합니다. MCP 서버는 로컬 `stdio`로 실행되므로 `azd up`(또는 `azd provision`)은 인프라만 프로비저닝하며 별도의 Azure 호스팅 서비스는 배포하지 않습니다.

### 사전 준비

- **유료 Azure 구독** (MAI 이미지 모델은 무료 티어 0에서 RPM 쿼터가 `0`입니다)
- Bicep이 데이터 플레인 RBAC 역할 할당을 생성할 수 있도록 대상 구독 또는 리소스 그룹의 **Owner** 또는 **User Access Administrator** 권한
- [Azure Developer CLI (`azd`)](https://learn.microsoft.com/azure/developer/azure-developer-cli/install-azd) 및 [Azure CLI (`az`)](https://learn.microsoft.com/cli/azure/install-azure-cli)

### 프로비저닝되는 리소스

`azd up`을 실행하면 `AZURE_LOCATION`의 `rg-<environmentName>` 리소스 그룹 아래에 다음 리소스가 생성됩니다.

- **Microsoft Foundry 계정** (`Microsoft.CognitiveServices/accounts`, `kind: 'AIServices'`, `S0`, `allowProjectManagement: true`, 사용자 지정 하위 도메인, System-assigned Managed Identity) — MAI 이미지 API와 Azure Speech API를 함께 제공
- **기본 Microsoft Foundry 프로젝트** (`Microsoft.CognitiveServices/accounts/projects`, System-assigned Managed Identity) — Foundry 계정에 **Foundry User** 역할 자동 할당
- **이미지 모델 배포** (`Microsoft.CognitiveServices/accounts/deployments`): `MAI-Image-2.7` (`format: 'Microsoft'`, `version: '2026-11-02'`, `GlobalStandard`, 용량 `1`)
- **`AZURE_PRINCIPAL_ID`에 대한 데이터 플레인 RBAC 할당**: **Foundry User** (`53ca6127-db72-4b80-b1b0-d745d6d5456d`), **Cognitive Services User** (`a97b65f3-24c7-4388-baec-2e87135dc908`), **Cognitive Services Speech User** (`f2dc8367-1007-4938-bd23-fe263f013447`)

### 지원 리전

`AZURE_LOCATION`은 `MAI-Image-2.7`, Neural TTS, 빠른 전사(Fast Transcription)를 모두 지원하는 `eastus`, `swedencentral`, `westeurope`, `westus`로 제한됩니다. 구독 내 실제 모델 가용 여부는 `az cognitiveservices model list --location <region>`으로 확인하십시오.

### 프로비저닝 및 파라미터 조정

기본 설정으로 템플릿 초기화와 프로비저닝을 한 번에 실행합니다.

```bash
azd auth login
azd init --template justinyoo/foundry-media-mcp-server --up
```

프로비저닝 전에 기본값을 변경하려면 `--up` 없이 초기화한 뒤 `azd env set`으로 변수를 지정하고 `azd up`을 실행합니다.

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

프로비저닝이 끝나면 초기화된 `foundry-media-mcp-server` 디렉터리에서 비민감 출력을 조회합니다.

```bash
cd foundry-media-mcp-server
azd env get-values
```

출력된 `FOUNDRY_ENDPOINT`, `MAI_IMAGE_DEPLOYMENT`, `SPEECH_ENDPOINT`, `SPEECH_REGION` 값을 `.env`에 복사하거나 `foundry-media-mcp init`에 입력합니다.

보안상 Bicep 출력은 `FOUNDRY_API_KEY`를 **절대** 내보내지 않습니다. API 키 인증을 사용할 때는 Azure 포털이나 Azure CLI(`azd env get-values`의 `AZURE_RESOURCE_GROUP`, `AZURE_AI_ACCOUNT_NAME` 사용)로 키를 조회하십시오. `SPEECH_KEY`를 비워 두면 `FOUNDRY_API_KEY`가 자동으로 재사용됩니다.

```bash
az cognitiveservices account keys list --name <ai-account-name> --resource-group <resource-group>
```

`.azure/`와 `.env`는 로컬에만 보관하고 절대 커밋하지 마십시오(두 경로 모두 `.gitignore`에 포함되어 있습니다).

### 프리뷰, 승인 및 비용 안내

- `MAI-Image-2.7`은 SLA가 제공되지 않는 프리뷰 모델이며, 프리뷰 버전은 시간이 지나면 은퇴할 수 있습니다. 새 버전으로 전환할 때는 `MAI_IMAGE_MODEL_NAME`과 `MAI_IMAGE_MODEL_VERSION`을 업데이트하십시오.
- 기본 Neural TTS, 내장 보이스, 빠른 전사(Fast Transcription), Voice Live는 별도 승인 없이 사용할 수 있으며, Custom Neural Voice·Personal Voice(인스턴트 보이스 클로닝)·Custom TTS Avatar는 Microsoft [Limited Access](https://aka.ms/customneural) 승인이 필요합니다.
- 프로비저닝된 Foundry(`S0`) 계정으로 이미지나 음성 API를 호출하면 종량제 Azure 요금이 발생합니다.

### 리소스 정리

사용이 끝나면 프로비저닝한 리소스 그룹과 리소스를 삭제합니다.

```bash
azd down
```

같은 환경 이름으로 곧바로 다시 프로비저닝하려면 `--purge` 옵션(`azd down --purge`)을 함께 지정해 일시 삭제된 Cognitive Services 계정을 완전히 제거하십시오.

## `.env` 파일

서버는 시작할 때 `.env` 파일을 한 번 읽고, 프로세스 환경 변수에 없거나 값이 비어 있는 항목을 채웁니다. 비어 있지 않은 프로세스 환경 변수는 `.env`의 값보다 우선합니다. 서버는 다음 순서로 파일을 탐색해 처음 발견한 파일 하나만 읽습니다.

1. `FOUNDRY_MEDIA_MCP_ENV_FILE`에 지정한 파일
2. 실행 파일과 같은 폴더의 `.env`. 게시한 실행 파일은 이 위치를 사용합니다.
3. 소스에서 빌드하거나 `dotnet run`으로 실행할 때는 `src/FoundryMediaMcp/.env`

`FOUNDRY_MEDIA_MCP_ENV_FILE`에 지정한 파일이 없으면 표준 오류에 경고를 남기고 `.env` 값 없이 시작합니다. 값 안의 `${VAR}` 참조는 확장하지 않고 그대로 사용합니다.

### `init`을 통한 대화형 설정

`foundry-media-mcp init`을 실행하면 터미널에서 설정을 입력해 `.env`를 만들거나 수정할 수 있습니다. 명령 예시는 [빠른 시작](../README.md#빠른-시작) 또는 [Copilot 설정](copilot-setup.md#소스에서-빌드-및-게시)을 참고하십시오. 수동으로 설정하려면 [`.env.example`](../../../src/FoundryMediaMcp/.env.example)을 프로젝트 폴더나 게시된 실행 파일 폴더에 `.env`로 복사한 뒤 필요한 값을 입력합니다.

`init`은 위 탐색 순서로 발견한 첫 번째 기존 파일을 수정합니다. 파일이 없으면 게시 바이너리는 실행 파일 폴더에, 소스 빌드와 `dotnet run`은 프로젝트 폴더에 생성합니다. `FOUNDRY_MEDIA_MCP_ENV_FILE`을 설정하면 파일이 아직 없더라도 해당 절대 경로에 저장하며, 부모 폴더는 미리 만들어 두어야 합니다.

각 프롬프트에는 `(Enter: keep, !clear: clear)`가 표시됩니다. Enter를 눌러 기존 값을 유지하거나 `!clear`를 입력해 값을 비울 수 있습니다. 이미지와 음성 중 필요한 항목만 설정해도 됩니다. 비밀 키는 기존 값과 새 입력 모두 화면에 표시하지 않으며, 프로세스 환경 변수의 값을 파일에 복사하지 않습니다. 마지막 저장 확인 프롬프트에 `y` 또는 `yes`를 입력해야 변경 사항을 저장합니다. 기본 응답은 저장하지 않음이며, Escape, Ctrl+C 또는 EOF로 취소할 수 있습니다.

`init`은 대화형 터미널에서만 실행할 수 있으며 파이프와 입력·출력 리디렉션은 지원하지 않습니다. 기존 주석과 다른 변수는 유지하지만 여러 줄 값, `export` 등 지원하지 않는 구문이 있으면 파일을 수정하지 않고 오류를 반환합니다. 새 값에 줄바꿈이나 제어 문자가 포함되거나 서버에서 동일한 값으로 다시 읽을 수 없으면 재입력해야 합니다. 서버가 값을 읽을 때 앞뒤 공백을 제거하므로 앞뒤 공백이 있는 값도 허용하지 않습니다.

### 보안 및 파일 권한

저장 시 같은 폴더의 임시 파일에 기록한 뒤 대상 파일을 원자적(Atomic)으로 교체하며, Linux/macOS에서는 임시 파일과 최종 파일 모두 권한을 600으로 제한합니다. 심볼릭 링크(Symbolic link)나 junction을 포함하는 저장 경로는 거부합니다. 다른 프로세스가 동시에 경로를 바꿀 수 있으므로 설정 폴더의 쓰기 권한도 신뢰할 수 있는 사용자로 제한하십시오.

`.env`는 `.gitignore`에 포함되어 있습니다. 키를 평문으로 저장하므로 파일 접근 권한을 제한하고 파일을 공유하지 마십시오.

서버는 Foundry 및 Speech 서비스에 연결할 때 HTTPS를 사용합니다. HTTP는 로컬 모의 테스트의 루프백(Loopback) 주소에만 허용합니다.

소스 코드나 공유 설정 파일에 키를 넣지 말고, 로컬 자격 증명 보관 방식과 파일 보호 상태를 확인하십시오. 서버의 기본 로그에는 키, 프롬프트, 음성 내용 및 원격 오류 본문을 기록하지 않습니다.
