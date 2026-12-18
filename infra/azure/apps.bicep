// Die Apps von AISPA Studio auf Container Apps (T-176), aufgerufen aus main.bicep.
// - app: ein Container API (Rolle Api) und ein Container Web (nginx) in einer Instanz. nginx erreicht die API über localhost. Das Ingress
//   von Container Apps leitet nach dem Namen (Host) weiter; mit zwei getrennten Apps müsste nginx den Host der Anfrage ersetzen, und die
//   Passkeys brauchen den ursprünglichen. Sticky Sessions am Ingress halten jede Live-Verbindung (WebSocket, Server-Sent Events,
//   Long Polling) an einer Instanz; Redis verteilt die Meldungen zwischen den Instanzen.
// - worker: Rolle Worker, genau eine Instanz, nie Scale-to-zero (Hintergrunddienste, Mail-Queue; ADR 0087).
param namePrefix string
param location string
param environmentId string
param environmentDomain string
param apiImage string
param webImage string
param registries array
param registrySecrets array

@secure()
param databaseConnection string

@secure()
param redisConnection string

param minReplicas int
param maxReplicas int
param publicUrl string
param ingressNetworks array
param extraSettings object

@secure()
param extraSecrets object

var appName = '${namePrefix}-app'
var effectivePublicUrl = empty(publicUrl) ? 'https://${appName}.${environmentDomain}' : publicUrl
var serverDomain = split(replace(replace(effectivePublicUrl, 'https://', ''), 'http://', ''), '/')[0]

var extraSecretList = [for item in items(extraSecrets): { name: toLower(replace(item.key, '_', '-')), value: string(item.value) }]
var extraEnv = [for item in items(extraSettings): { name: item.key, value: string(item.value) }]
var extraSecretEnv = [for item in items(extraSecrets): { name: item.key, secretRef: toLower(replace(item.key, '_', '-')) }]
var networkEnv = [for (network, index) in ingressNetworks: { name: 'Hosting__ForwardedHeaders__KnownNetworks__${index}', value: string(network) }]

var secrets = concat(
  [
    { name: 'database-connection', value: databaseConnection }
    { name: 'redis-connection', value: redisConnection }
  ],
  registrySecrets,
  extraSecretList
)

// Gemeinsam für API und Worker. Die Datenbank migriert der Job, nicht der Start (Database__MigrateOnStartup=false).
var instanceEnv = concat(
  [
    { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
    { name: 'ConnectionStrings__aispadb', secretRef: 'database-connection' }
    { name: 'ConnectionStrings__redis', secretRef: 'redis-connection' }
    { name: 'Live__Backplane', value: 'Redis' }
    { name: 'DataProtection__Store', value: 'Database' }
    { name: 'Database__MigrateOnStartup', value: 'false' }
    { name: 'Demo__Enabled', value: 'false' }
    { name: 'Hosting__HealthEndpoints', value: 'true' }
    { name: 'OnlineBooking__PublicUrl', value: effectivePublicUrl }
    { name: 'Passkeys__ServerDomain', value: serverDomain }
  ],
  extraEnv,
  extraSecretEnv
)

// Ingress von Container Apps und nginx stehen vor der API: ForwardLimit 2. nginx und API laufen in einer Instanz, Loopback gilt der API
// ohne weitere Angabe als vertrauter Proxy; das Netz des Ingress steht in ingressNetworks (sonst bleibt die Adresse des Ingress).
var forwardedEnv = concat(
  [
    { name: 'Hosting__ForwardedHeaders__Enabled', value: 'true' }
    { name: 'Hosting__ForwardedHeaders__ForwardLimit', value: '2' }
  ],
  networkEnv
)

// nginx im Web-Image spricht die API unter dem Namen api an (docker/nginx.conf). In der gemeinsamen Instanz liegt sie auf localhost.
// Das Ingress von Container Apps ist der einzige Absender: seine X-Forwarded-Proto-Kopfzeile gilt (Block geo in nginx.conf). Zwei Hälften statt 0.0.0.0/0: Das Netz default belegt 0.0.0.0/0 schon.
var webStartScript = '''
sed -i 's#api:8080#127.0.0.1:8080#g' /etc/nginx/conf.d/default.conf
mkdir -p /etc/nginx/conf.d/ingress
echo '0.0.0.0/1 1;' > /etc/nginx/conf.d/ingress/containerapps.conf
echo '128.0.0.0/1 1;' >> /etc/nginx/conf.d/ingress/containerapps.conf
exec nginx -g 'daemon off;'
'''

resource app 'Microsoft.App/containerApps@2024-03-01' = {
  name: appName
  location: location
  properties: {
    environmentId: environmentId
    workloadProfileName: 'Consumption'
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        targetPort: 80
        transport: 'auto'
        allowInsecure: false
        stickySessions: { affinity: 'sticky' }
      }
      secrets: secrets
      registries: registries
    }
    template: {
      containers: [
        {
          name: 'api'
          image: apiImage
          env: concat(instanceEnv, forwardedEnv, [{ name: 'Hosting__Role', value: 'Api' }])
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
          probes: [
            {
              type: 'Startup'
              httpGet: { port: 8080, path: '/health' }
              initialDelaySeconds: 5
              periodSeconds: 5
              failureThreshold: 36
            }
            {
              type: 'Readiness'
              httpGet: { port: 8080, path: '/health' }
              periodSeconds: 10
              failureThreshold: 3
            }
            {
              type: 'Liveness'
              httpGet: { port: 8080, path: '/alive' }
              periodSeconds: 20
              failureThreshold: 3
            }
          ]
        }
        {
          name: 'web'
          image: webImage
          command: ['sh', '-c']
          args: [webStartScript]
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
          probes: [
            {
              type: 'Readiness'
              httpGet: { port: 80, path: '/anmelden/' }
              periodSeconds: 10
            }
            {
              type: 'Liveness'
              httpGet: { port: 80, path: '/anmelden/' }
              periodSeconds: 20
            }
          ]
        }
      ]
      scale: {
        minReplicas: minReplicas
        maxReplicas: maxReplicas
        rules: [
          {
            name: 'http'
            http: { metadata: { concurrentRequests: '50' } }
          }
        ]
      }
    }
  }
}

resource worker 'Microsoft.App/containerApps@2024-03-01' = {
  name: '${namePrefix}-worker'
  location: location
  properties: {
    environmentId: environmentId
    workloadProfileName: 'Consumption'
    configuration: {
      activeRevisionsMode: 'Single'
      secrets: secrets
      registries: registries
    }
    template: {
      containers: [
        {
          name: 'worker'
          image: apiImage
          env: concat(instanceEnv, [{ name: 'Hosting__Role', value: 'Worker' }])
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
          probes: [
            {
              type: 'Startup'
              httpGet: { port: 8080, path: '/health' }
              initialDelaySeconds: 5
              periodSeconds: 5
              failureThreshold: 36
            }
            {
              type: 'Liveness'
              httpGet: { port: 8080, path: '/alive' }
              periodSeconds: 20
              failureThreshold: 3
            }
          ]
        }
      ]
      // Genau eine Instanz, nie null: Hintergrunddienste und Mail-Queue laufen nur hier (ADR 0087).
      scale: {
        minReplicas: 1
        maxReplicas: 1
      }
    }
  }
}

output url string = effectivePublicUrl
