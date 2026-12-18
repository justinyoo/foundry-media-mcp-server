type modelDeployment = {
  @description('Deployment name referenced by API callers.')
  name: string

  @description('Model provider format (for example, Microsoft).')
  format: string

  @description('Model catalog name (for example, MAI-Image-2.7).')
  modelName: string

  @description('Model catalog version (for example, 2026-11-02).')
  modelVersion: string

  @description('Deployment SKU name (for example, GlobalStandard).')
  skuName: string

  @description('Deployment capacity units.')
  skuCapacity: int
}

@description('Name of the Microsoft Foundry account.')
param name string

@description('Name of the default Microsoft Foundry project.')
param projectName string

@description('Azure region for the Microsoft Foundry account and project.')
param location string = resourceGroup().location

@description('Tags applied to the Microsoft Foundry resources.')
param tags object = {}

@description('SKU name for the Microsoft Foundry account.')
param skuName string = 'S0'

@description('Disable API key authentication and require Microsoft Entra ID.')
param disableLocalAuth bool = false

@description('Model deployments to create on the Microsoft Foundry account.')
param deployments modelDeployment[] = []

@description('Object ID of the user or service principal granted data-plane RBAC roles.')
param principalId string = ''

@description('Principal type for principalId.')
@allowed([
  'User'
  'ServicePrincipal'
])
param principalType string = 'User'

var customSubDomainName = toLower(name)

// Use role definition GUIDs directly so assignments stay stable during role renames.
var foundryUserRoleDefinitionId = '53ca6127-db72-4b80-b1b0-d745d6d5456d' // Foundry User (formerly Azure AI User)
var cognitiveServicesUserRoleDefinitionId = 'a97b65f3-24c7-4388-baec-2e87135dc908' // Cognitive Services User
var cognitiveServicesSpeechUserRoleDefinitionId = 'f2dc8367-1007-4938-bd23-fe263f013447' // Cognitive Services Speech User

resource foundryAccount 'Microsoft.CognitiveServices/accounts@2025-06-01' = {
  name: name
  location: location
  tags: tags
  kind: 'AIServices'
  sku: {
    name: skuName
  }
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    allowProjectManagement: true
    customSubDomainName: customSubDomainName
    disableLocalAuth: disableLocalAuth
    publicNetworkAccess: 'Enabled'
  }
}

resource foundryProject 'Microsoft.CognitiveServices/accounts/projects@2025-06-01' = {
  parent: foundryAccount
  name: projectName
  location: location
  tags: tags
  identity: {
    type: 'SystemAssigned'
  }
  properties: {}
}

// Serialize model deployments after project creation because the Cognitive Services
// control plane rejects concurrent writes under the same account.
@batchSize(1)
resource modelDeployments 'Microsoft.CognitiveServices/accounts/deployments@2025-06-01' = [
  for deployment in deployments: {
    parent: foundryAccount
    name: deployment.name
    dependsOn: [
      foundryProject
    ]
    sku: {
      name: deployment.skuName
      capacity: deployment.skuCapacity
    }
    properties: {
      model: {
        format: deployment.format
        name: deployment.modelName
        version: deployment.modelVersion
      }
    }
  }
]

resource projectFoundryUserRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(foundryAccount.id, foundryProject.id, foundryUserRoleDefinitionId)
  scope: foundryAccount
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', foundryUserRoleDefinitionId)
    principalId: foundryProject.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

resource principalFoundryUserRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (!empty(principalId)) {
  name: guid(foundryAccount.id, principalId, foundryUserRoleDefinitionId)
  scope: foundryAccount
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', foundryUserRoleDefinitionId)
    principalId: principalId
    principalType: principalType
  }
}

resource principalCognitiveServicesUserRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (!empty(principalId)) {
  name: guid(foundryAccount.id, principalId, cognitiveServicesUserRoleDefinitionId)
  scope: foundryAccount
  properties: {
    roleDefinitionId: subscriptionResourceId(
      'Microsoft.Authorization/roleDefinitions',
      cognitiveServicesUserRoleDefinitionId
    )
    principalId: principalId
    principalType: principalType
  }
}

resource principalSpeechUserRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (!empty(principalId)) {
  name: guid(foundryAccount.id, principalId, cognitiveServicesSpeechUserRoleDefinitionId)
  scope: foundryAccount
  properties: {
    roleDefinitionId: subscriptionResourceId(
      'Microsoft.Authorization/roleDefinitions',
      cognitiveServicesSpeechUserRoleDefinitionId
    )
    principalId: principalId
    principalType: principalType
  }
}

output id string = foundryAccount.id
output name string = foundryAccount.name
output location string = foundryAccount.location
output endpoint string = 'https://${customSubDomainName}.services.ai.azure.com'
output speechEndpoint string = 'https://${customSubDomainName}.cognitiveservices.azure.com'
output projectName string = foundryProject.name
output projectEndpoint string = 'https://${customSubDomainName}.services.ai.azure.com/api/projects/${foundryProject.name}'
