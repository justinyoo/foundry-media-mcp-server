targetScope = 'subscription'

@minLength(1)
@maxLength(64)
@description('Name of the azd environment used to generate a short unique hash for resource names.')
param environmentName string

@minLength(1)
@description('Azure region for the resource group and Microsoft Foundry resource (supports MAI-Image-2.7, Neural TTS, and Fast Transcription).')
@allowed([
  'eastus'
  'swedencentral'
  'westeurope'
  'westus'
])
@metadata({
  azd: {
    type: 'location'
  }
})
param location string

@description('Object ID of the user or service principal to assign data-plane RBAC roles.')
param principalId string = ''

@description('Type of principal referenced by principalId. Use User for local runs and ServicePrincipal for CI/CD.')
@allowed([
  'User'
  'ServicePrincipal'
])
param principalType string = 'User'

@description('Disable API key authentication and require Microsoft Entra ID.')
param disableLocalAuth bool = false

@description('Deployment name for the MAI image model. Maps to MAI_IMAGE_DEPLOYMENT.')
param imageDeploymentName string = 'MAI-Image-2.7'

@description('Catalog format for the image model deployment.')
param imageModelFormat string = 'Microsoft'

@description('Catalog model name for the image model deployment (for example, MAI-Image-2.7, MAI-Image-2.7-Flash, or MAI-Image-2.6).')
param imageModelName string = 'MAI-Image-2.7'

@description('Catalog model version for the image model deployment.')
param imageModelVersion string = '2026-11-02'

@description('Deployment SKU name for the image model.')
param imageDeploymentSkuName string = 'GlobalStandard'

@minValue(1)
@description('Deployment capacity for the image model.')
param imageDeploymentCapacity int = 1

@description('Create a separate Microsoft Foundry account with fal video model deployments. Requires the Fal.EnableDeploy preview feature and acceptance of the fal Terms of Service.')
param deployFalVideo bool = false

@description('Azure region for the fal video account (supports all five fal video models).')
@allowed([
  'eastus2'
])
param videoLocation string = 'eastus2'

var abbrs = loadJsonContent('./abbreviations.json')
var resourceToken = toLower(uniqueString(subscription().id, environmentName, location))
var tags = {
  'azd-env-name': environmentName
}

var deployments = [
  {
    name: imageDeploymentName
    format: imageModelFormat
    modelName: imageModelName
    modelVersion: imageModelVersion
    skuName: imageDeploymentSkuName
    skuCapacity: imageDeploymentCapacity
  }
]

// Deployment names match the defaults of the FAL_*_DEPLOYMENT server settings.
var falModels = [
  { name: 'Fal-Kling-V3-Pro', skuName: 'DataZoneStandard' }
  { name: 'Fal-LTX-2.5-Fast', skuName: 'GlobalStandard' }
  { name: 'Fal-LTX-2.5-Pro', skuName: 'GlobalStandard' }
  { name: 'Fal-MiniMax-H3-Max', skuName: 'GlobalStandard' }
  { name: 'Fal-MiniMax-H3-Max-Turbo', skuName: 'GlobalStandard' }
]

var falDeployments = [
  for model in falModels: {
    name: model.name
    format: 'fal.ai'
    modelName: model.name
    modelVersion: '2026-11-02'
    skuName: model.skuName
    skuCapacity: 2
  }
]

resource rg 'Microsoft.Resources/resourceGroups@2024-11-01' = {
  name: '${abbrs.resourcesResourceGroups}${environmentName}'
  location: location
  tags: tags
}

module foundry './modules/foundry.bicep' = {
  name: 'foundry'
  scope: rg
  params: {
    name: '${abbrs.cognitiveServicesAccounts}${resourceToken}'
    projectName: 'proj-${resourceToken}'
    location: location
    tags: tags
    disableLocalAuth: disableLocalAuth
    deployments: deployments
    principalId: principalId
    principalType: principalType
  }
}

// fal models are not available in most regions that support the image and speech models.
module foundryVideo './modules/foundry.bicep' = if (deployFalVideo) {
  name: 'foundry-video'
  scope: rg
  params: {
    name: '${abbrs.cognitiveServicesAccounts}video-${resourceToken}'
    projectName: 'proj-video-${resourceToken}'
    location: videoLocation
    tags: tags
    disableLocalAuth: disableLocalAuth
    deployments: falDeployments
    principalId: principalId
    principalType: principalType
  }
}

// Standard azd outputs
output AZURE_LOCATION string = location
output AZURE_TENANT_ID string = tenant().tenantId
output AZURE_RESOURCE_GROUP string = rg.name

// Resource metadata outputs
output AZURE_AI_ACCOUNT_NAME string = foundry.outputs.name
output AZURE_AI_PROJECT_NAME string = foundry.outputs.projectName
output AZURE_AI_PROJECT_ENDPOINT string = foundry.outputs.projectEndpoint
output AZURE_AI_VIDEO_ACCOUNT_NAME string = foundryVideo.?outputs.name ?? ''

// Non-secret outputs matching FoundryMediaMcp environment variables.
// Never emit API keys (FOUNDRY_API_KEY, VIDEO_KEY, SPEECH_KEY) from Bicep outputs.
output FOUNDRY_ENDPOINT string = foundry.outputs.endpoint
output MAI_IMAGE_DEPLOYMENT string = imageDeploymentName
output VIDEO_ENDPOINT string = foundryVideo.?outputs.endpoint ?? ''
output SPEECH_ENDPOINT string = foundry.outputs.speechEndpoint
output SPEECH_REGION string = foundry.outputs.location
output SPEECH_RESOURCE_ID string = foundry.outputs.id
