// Everything the application needs in Azure: the API, its database, the daily backup and the monitoring.
// Deployed by infra/deploy.sh. See docs/azure/deployment.md.

@description('Azure region. Canada Central keeps the data in Canada.')
param location string = 'canadacentral'

@description('Prefix of the resource names.')
@maxLength(10)
param prefix string = 'moisson'

@description('Tag of the images to run, such as the full commit id.')
param imageTag string

@description('GitHub Container Registry path of the images.')
param imageRepository string = 'ghcr.io/hack4impact/moisson-project'

@description('false creates everything but the API, so the database is updated before the new version starts.')
param deployApi bool = true

@description('PostgreSQL administrator.')
param postgresAdminLogin string = 'moissonadmin'

@secure()
@description('Password of the PostgreSQL administrator. Never written in the repository.')
@minLength(16)
param postgresPassword string

@description('Public age key that encrypts the backups. It starts with age1.')
param backupAgeRecipient string

@description('Days a backup is kept. Temporary value until Moisson Montréal confirms the retention.')
@minValue(1)
param backupRetentionDays int = 30

@description('Email that receives the alert when a backup fails.')
param alertEmail string

@description('Work email of the first Admin. Only used while the application has no account.')
param firstAdminEmail string

@description('Official details printed on the receipts, with the names of the ReceiptIssuer section of the API settings.')
param receiptIssuer object = {}

var suffix = uniqueString(resourceGroup().id)
var databaseName = 'moisson'
var apiImage = '${imageRepository}/api:${imageTag}'
var backupImage = '${imageRepository}/db-backup:${imageTag}'
var connectionString = 'Host=${postgres.properties.fullyQualifiedDomainName};Database=${databaseName};Username=${postgresAdminLogin};Password=${postgresPassword};SSL Mode=VerifyFull;GSS Encryption Mode=Disable'
var blobDataContributor = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', 'ba92f5b4-2d11-453d-a403-e96b0029c9fe')

resource logs 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: '${prefix}-logs'
  location: location
  properties: {
    sku: {
      name: 'PerGB2018'
    }
    retentionInDays: 30
    workspaceCapping: {
      dailyQuotaGb: 1
    }
  }
}

resource insights 'Microsoft.Insights/components@2020-02-02' = {
  name: '${prefix}-insights'
  location: location
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: logs.id
  }
}

resource postgres 'Microsoft.DBforPostgreSQL/flexibleServers@2024-08-01' = {
  name: '${prefix}-pg-${suffix}'
  location: location
  sku: {
    name: 'Standard_B1ms'
    tier: 'Burstable'
  }
  properties: {
    version: '17'
    administratorLogin: postgresAdminLogin
    administratorLoginPassword: postgresPassword
    storage: {
      storageSizeGB: 32
    }
    backup: {
      backupRetentionDays: 7
      geoRedundantBackup: 'Disabled'
    }
    highAvailability: {
      mode: 'Disabled'
    }
  }

  resource database 'databases' = {
    name: databaseName
    properties: {
      charset: 'UTF8'
      collation: 'en_US.utf8'
    }
  }

  // Azure refuses an extension that is not listed here. The donor search uses this one.
  resource extensions 'configurations' = {
    name: 'azure.extensions'
    properties: {
      value: 'PG_TRGM'
      source: 'user-override'
    }
    dependsOn: [
      database
      allowAzure
    ]
  }

  // This special rule opens the server to connections from Azure only. The password and TLS are still required.
  resource allowAzure 'firewallRules' = {
    name: 'AllowAzureServices'
    properties: {
      startIpAddress: '0.0.0.0'
      endIpAddress: '0.0.0.0'
    }
  }
}

resource storage 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: take('${prefix}backup${suffix}', 24)
  location: location
  kind: 'StorageV2'
  sku: {
    // Keeps a second copy in Canada East.
    name: 'Standard_GRS'
  }
  properties: {
    accessTier: 'Cool'
    allowBlobPublicAccess: false
    minimumTlsVersion: 'TLS1_2'
    supportsHttpsTrafficOnly: true
  }

  resource blobs 'blobServices' = {
    name: 'default'

    resource backups 'containers' = {
      name: 'db-backups'
    }
  }
}

resource environment 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: '${prefix}-env'
  location: location
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: logs.properties.customerId
        sharedKey: logs.listKeys().primarySharedKey
      }
    }
  }
}

resource api 'Microsoft.App/containerApps@2024-03-01' = if (deployApi) {
  name: '${prefix}-api'
  location: location
  properties: {
    environmentId: environment.id
    configuration: {
      ingress: {
        external: true
        targetPort: 8080
        allowInsecure: false
      }
      secrets: [
        {
          name: 'connection-string'
          value: connectionString
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'api'
          image: apiImage
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
          env: concat(
            [
              {
                name: 'ConnectionStrings__Moisson'
                secretRef: 'connection-string'
              }
              {
                name: 'APPLICATIONINSIGHTS_CONNECTION_STRING'
                value: insights.properties.ConnectionString
              }
            ],
            map(items(receiptIssuer), item => {
              name: 'ReceiptIssuer__${item.key}'
              value: string(item.value)
            })
          )
          probes: [
            {
              type: 'Startup'
              httpGet: {
                path: '/health'
                port: 8080
              }
              periodSeconds: 5
              failureThreshold: 24
            }
            {
              type: 'Readiness'
              httpGet: {
                path: '/health'
                port: 8080
              }
              periodSeconds: 30
            }
          ]
        }
      ]
      scale: {
        // Stops when nobody uses the application. The first request then takes a few seconds more.
        minReplicas: 0
        maxReplicas: 2
      }
    }
  }
}

resource migrateJob 'Microsoft.App/jobs@2024-03-01' = {
  name: '${prefix}-migrate'
  location: location
  properties: {
    environmentId: environment.id
    configuration: {
      triggerType: 'Manual'
      replicaTimeout: 600
      replicaRetryLimit: 0
      manualTriggerConfig: {
        parallelism: 1
        replicaCompletionCount: 1
      }
      secrets: [
        {
          name: 'connection-string'
          value: connectionString
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'migrate'
          image: apiImage
          args: [
            'migrate'
          ]
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
          env: [
            {
              name: 'ConnectionStrings__Moisson'
              secretRef: 'connection-string'
            }
            {
              name: 'FirstAdminEmail'
              value: firstAdminEmail
            }
          ]
        }
      ]
    }
  }
}

resource backupJob 'Microsoft.App/jobs@2024-03-01' = {
  name: '${prefix}-backup'
  location: location
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    environmentId: environment.id
    configuration: {
      triggerType: 'Schedule'
      replicaTimeout: 1800
      replicaRetryLimit: 1
      scheduleTriggerConfig: {
        // 07:00 UTC: 2:00 or 3:00 in Montréal.
        cronExpression: '0 7 * * *'
        parallelism: 1
        replicaCompletionCount: 1
      }
      secrets: [
        {
          name: 'postgres-password'
          value: postgresPassword
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'backup'
          image: backupImage
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
          env: [
            {
              name: 'PGHOST'
              value: postgres.properties.fullyQualifiedDomainName
            }
            {
              name: 'PGUSER'
              value: postgresAdminLogin
            }
            {
              name: 'PGPASSWORD'
              secretRef: 'postgres-password'
            }
            {
              name: 'PGDATABASE'
              value: databaseName
            }
            {
              name: 'PGSSLMODE'
              value: 'verify-full'
            }
            {
              name: 'PGSSLROOTCERT'
              value: 'system'
            }
            {
              name: 'BACKUP_AGE_RECIPIENT'
              value: backupAgeRecipient
            }
            {
              name: 'BACKUP_STORAGE_URL'
              value: '${storage.properties.primaryEndpoints.blob}db-backups'
            }
            {
              name: 'BACKUP_RETENTION_DAYS'
              value: string(backupRetentionDays)
            }
          ]
        }
      ]
    }
  }
}

// The backup job can read, write and delete the backups, and nothing else in the subscription.
resource backupAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storage::blobs::backups.id, backupJob.id, blobDataContributor)
  scope: storage::blobs::backups
  properties: {
    principalId: backupJob.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: blobDataContributor
  }
}

resource alertGroup 'Microsoft.Insights/actionGroups@2023-01-01' = {
  name: '${prefix}-alerts'
  location: 'global'
  properties: {
    enabled: true
    groupShortName: 'moisson'
    emailReceivers: [
      {
        name: 'team'
        emailAddress: alertEmail
        useCommonAlertSchema: true
      }
    ]
  }
}

// Looks for the success line rather than for an error, so a backup that never started is also reported.
resource backupAlert 'Microsoft.Insights/scheduledQueryRules@2023-03-15-preview' = {
  name: '${prefix}-no-backup'
  location: location
  properties: {
    displayName: 'No database backup in the last day'
    severity: 1
    enabled: true
    scopes: [
      logs.id
    ]
    evaluationFrequency: 'PT1H'
    windowSize: 'P1D'
    skipQueryValidation: true
    criteria: {
      allOf: [
        {
          query: 'union isfuzzy=true (datatable(Log_s: string, ContainerJobName_s: string, TimeGenerated: datetime)[]), ContainerAppConsoleLogs_CL | where ContainerJobName_s == "${prefix}-backup" and Log_s contains "SUCCESS backup="'
          timeAggregation: 'Count'
          operator: 'LessThan'
          threshold: 1
        }
      ]
    }
    autoMitigate: true
    actions: {
      actionGroups: [
        alertGroup.id
      ]
    }
  }
}

output apiUrl string = deployApi ? 'https://${api!.properties.configuration.ingress.fqdn}' : ''
output migrateJobName string = migrateJob.name
output backupJobName string = backupJob.name
output postgresHost string = postgres.properties.fullyQualifiedDomainName
output backupStorageAccount string = storage.name
