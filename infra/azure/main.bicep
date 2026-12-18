// AISPA Studio auf Azure Container Apps (ADR 0016, ADR 0087, T-176). Aufruf und Folgen: docs/installation/azure.md.
// Bausteine: Log Analytics, Container Apps Environment, PostgreSQL Flexible Server, Valkey (Redis-Protokoll) als Container App,
// Job für die Datenbank-Migration und (mit deployApps) die beiden Apps "app" (API plus Web) und "worker" (siehe apps.bicep).
// Keine Geheimnisse im Repository: Passwörter kommen als @secure()-Parameter, in main.bicepparam aus Umgebungsvariablen.
targetScope = 'resourceGroup'

@description('Kurzer Namensanfang aller Ressourcen (Kleinbuchstaben und Ziffern).')
@minLength(3)
@maxLength(12)
param namePrefix string = 'aispa'

@description('Region der Ressourcen; Standard ist die der Ressourcengruppe.')
param location string = resourceGroup().location

@description('Versionsnummer der Images ohne v, zum Beispiel 1.2.3 (Tag in der Registry). Keine bewegliche Marke wie latest.')
@minLength(1)
param imageVersion string

@description('Registry mit Pfad, aus der die Images kommen. Für eine eigene Azure Container Registry hier deren Adresse eintragen.')
param imageRegistry string = 'ghcr.io/vompa'

@description('Benutzername der Registry, nur wenn die Images privat sind. Leer: anonym ziehen.')
param registryUsername string = ''

@description('Passwort oder Token der Registry, nur zusammen mit registryUsername.')
@secure()
param registryPassword string = ''

@description('false (Standard): nur Infrastruktur und Migrations-Job anlegen, die Apps nicht. Erst nach dem Lauf des Jobs mit true aufrufen, damit die Apps nie auf eine leere oder alte Datenbank treffen.')
param deployApps bool = false

@description('Mindestzahl der Instanzen der App (API plus Web). 1 ist der Standard; 0 erlaubt Scale-to-zero mit Kaltstart (Folgen in docs/installation/azure.md).')
@minValue(0)
@maxValue(10)
param minReplicas int = 1

@description('Höchstzahl der Instanzen der App (API plus Web).')
@minValue(1)
@maxValue(10)
param maxReplicas int = 3

@description('SKU von PostgreSQL. Standard ist die kleinste sinnvolle Stufe (Burstable B1ms: 1 vCore, 2 GiB).')
param postgresSkuName string = 'Standard_B1ms'

@allowed(['Burstable', 'GeneralPurpose', 'MemoryOptimized'])
param postgresSkuTier string = 'Burstable'

@minValue(32)
param postgresStorageGb int = 32

@description('Benutzername des Datenbank-Administrators.')
param postgresAdminUser string = 'aispaadmin'

@description('Passwort des Datenbank-Administrators. Nur Buchstaben und Ziffern: Es steht in einer Verbindungszeichenfolge.')
@secure()
@minLength(16)
param postgresAdminPassword string

@description('Passwort des Valkey-Containers. Nur Buchstaben und Ziffern, kein Komma.')
@secure()
@minLength(16)
param redisPassword string

@description('Verbindungszeichenfolge eines vorhandenen Redis-Dienstes (zum Beispiel Azure Managed Redis). Leer: ein Valkey-Container wird mitgeliefert.')
@secure()
param externalRedisConnection string = ''

@description('Image für den Valkey-Container (nur ohne externalRedisConnection).')
param redisImage string = 'docker.io/valkey/valkey:8-alpine'

@description('Öffentliche Adresse mit https://, wenn der Server unter einem eigenen Namen läuft. Leer: die Adresse von Azure.')
param publicUrl string = ''

@description('Netze (CIDR) des Azure-Ingress, damit die API die Adresse der Besucher erkennt. Leer: die API sieht die Adresse des Ingress.')
param ingressNetworks array = []

@description('Weitere Einstellungen der API und des Workers als Umgebungsvariablen, zum Beispiel Mail__Smtp__Host.')
param extraSettings object = {}

@description('Weitere geheime Einstellungen, zum Beispiel Mail__Smtp__Password oder HealthData__Keys__2026-1.')
@secure()
param extraSecrets object = {}

var uniqueSuffix = take(uniqueString(resourceGroup().id), 6)
var postgresServerName = '${namePrefix}-pg-${uniqueSuffix}'
var databaseName = 'aispadb'
var redisAppName = '${namePrefix}-redis'
var useBundledRedis = empty(externalRedisConnection)
var redisConnection = useBundledRedis ? '${redisAppName}:6379,password=${redisPassword}' : externalRedisConnection
var apiImageName = '${imageRegistry}/aispa-studio-api:${imageVersion}'
var webImageName = '${imageRegistry}/aispa-studio-web:${imageVersion}'
var registries = empty(registryUsername)
  ? []
  : [
      {
        server: split(imageRegistry, '/')[0]
        username: registryUsername
        passwordSecretRef: 'registry-password'
      }
    ]
var registrySecrets = empty(registryUsername) ? [] : [{ name: 'registry-password', value: registryPassword }]

resource logs 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: '${namePrefix}-logs'
  location: location
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
  }
}

resource environment 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: '${namePrefix}-env'
  location: location
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: logs.properties.customerId
        sharedKey: logs.listKeys().primarySharedKey
      }
    }
    workloadProfiles: [
      { name: 'Consumption', workloadProfileType: 'Consumption' }
    ]
  }
}

resource postgres 'Microsoft.DBforPostgreSQL/flexibleServers@2024-08-01' = {
  name: postgresServerName
  location: location
  sku: {
    name: postgresSkuName
    tier: postgresSkuTier
  }
  properties: {
    version: '17'
    administratorLogin: postgresAdminUser
    administratorLoginPassword: postgresAdminPassword
    storage: { storageSizeGB: postgresStorageGb }
    backup: {
      backupRetentionDays: 7
      geoRedundantBackup: 'Disabled'
    }
    highAvailability: { mode: 'Disabled' }
    network: { publicNetworkAccess: 'Enabled' }
  }
}

// Die Migrationen legen die Erweiterung btree_gist an (Ausschlussregeln im Kalender); Azure verlangt sie vorher in der Liste.
// Die Kindressourcen laufen nacheinander, denn der Server nimmt nur eine Änderung zugleich an.
resource postgresExtensions 'Microsoft.DBforPostgreSQL/flexibleServers/configurations@2024-08-01' = {
  parent: postgres
  name: 'azure.extensions'
  properties: {
    value: 'BTREE_GIST'
    source: 'user-override'
  }
}

resource database 'Microsoft.DBforPostgreSQL/flexibleServers/databases@2024-08-01' = {
  parent: postgres
  name: databaseName
  properties: {
    charset: 'UTF8'
    collation: 'en_US.utf8'
  }
  dependsOn: [postgresExtensions]
}

// Zugriff für Dienste in Azure (Container Apps). Der Zugang bleibt durch TLS und das Passwort geschützt; ein privates Netz ist ein Folgeschritt.
resource postgresAzureAccess 'Microsoft.DBforPostgreSQL/flexibleServers/firewallRules@2024-08-01' = {
  parent: postgres
  name: 'AllowAzureServices'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
  dependsOn: [database]
}

var connectionString = 'Host=${postgres.properties.fullyQualifiedDomainName};Database=${databaseName};Username=${postgresAdminUser};Password=${postgresAdminPassword};SSL Mode=Require'

resource redis 'Microsoft.App/containerApps@2024-03-01' = if (useBundledRedis) {
  name: redisAppName
  location: location
  properties: {
    environmentId: environment.id
    workloadProfileName: 'Consumption'
    configuration: {
      activeRevisionsMode: 'Single'
      secrets: [{ name: 'redis-password', value: redisPassword }]
      // Nur im Netz der Umgebung erreichbar (external: false), unter dem Namen der App.
      ingress: {
        external: false
        transport: 'tcp'
        targetPort: 6379
        exposedPort: 6379
      }
    }
    template: {
      containers: [
        {
          name: 'valkey'
          image: redisImage
          // Nur Pub/Sub für Live-Meldungen: nichts auf die Platte schreiben.
          command: ['sh', '-c']
          args: ['exec valkey-server --requirepass "$REDIS_PASSWORD" --save "" --appendonly no']
          env: [{ name: 'REDIS_PASSWORD', secretRef: 'redis-password' }]
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
          probes: [
            {
              type: 'Liveness'
              tcpSocket: { port: 6379 }
              periodSeconds: 20
            }
          ]
        }
      ]
      // Immer genau eine Instanz: ohne Redis fehlen die Live-Meldungen zwischen den Instanzen.
      scale: {
        minReplicas: 1
        maxReplicas: 1
      }
    }
  }
}

// Datenbank-Migration (Befehl migrate, ADR 0087). Startet nicht von selbst: nach jedem Update einmal starten, siehe docs/installation/azure.md.
resource migrateJob 'Microsoft.App/jobs@2024-03-01' = {
  name: '${namePrefix}-migrate'
  location: location
  properties: {
    environmentId: environment.id
    workloadProfileName: 'Consumption'
    configuration: {
      triggerType: 'Manual'
      replicaTimeout: 1800
      replicaRetryLimit: 0
      manualTriggerConfig: {
        parallelism: 1
        replicaCompletionCount: 1
      }
      secrets: concat([{ name: 'database-connection', value: connectionString }], registrySecrets)
      registries: registries
    }
    template: {
      containers: [
        {
          name: 'migrate'
          image: apiImageName
          args: ['migrate']
          env: [
            { name: 'ConnectionStrings__aispadb', secretRef: 'database-connection' }
            { name: 'DataProtection__Store', value: 'Database' }
            { name: 'Demo__Enabled', value: 'false' }
          ]
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
        }
      ]
    }
  }
  dependsOn: [postgresAzureAccess]
}

module apps 'apps.bicep' = if (deployApps) {
  name: 'apps'
  params: {
    namePrefix: namePrefix
    location: location
    environmentId: environment.id
    environmentDomain: environment.properties.defaultDomain
    apiImage: apiImageName
    webImage: webImageName
    registries: registries
    registrySecrets: registrySecrets
    databaseConnection: connectionString
    redisConnection: redisConnection
    minReplicas: minReplicas
    maxReplicas: maxReplicas
    publicUrl: publicUrl
    ingressNetworks: ingressNetworks
    extraSettings: extraSettings
    extraSecrets: extraSecrets
  }
  dependsOn: [redis, migrateJob]
}

output migrateJobName string = migrateJob.name
output postgresServer string = postgres.properties.fullyQualifiedDomainName
output appUrl string = deployApps ? apps!.outputs.url : ''
