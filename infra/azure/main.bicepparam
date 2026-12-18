// Beispielwerte für main.bicep (docs/installation/azure.md). Keine Geheimnisse: Passwörter kommen aus Umgebungsvariablen.
using 'main.bicep'

param namePrefix = 'aispa'
param imageVersion = '1.2.3'
// false: nur Infrastruktur und Migrations-Job; true: zusätzlich die Apps (Ablauf in der Anleitung, Schritte 1 bis 4).
param deployApps = false
param minReplicas = 1
param maxReplicas = 3
param postgresSkuName = 'Standard_B1ms'
param postgresSkuTier = 'Burstable'

param postgresAdminPassword = readEnvironmentVariable('AISPA_POSTGRES_PASSWORD')
param redisPassword = readEnvironmentVariable('AISPA_REDIS_PASSWORD')

// Nur bei einem eigenen Namen, einer privaten Registry oder weiteren Einstellungen:
// param publicUrl = 'https://spa.example.org'
// param registryUsername = '<benutzer>'
// param registryPassword = readEnvironmentVariable('AISPA_REGISTRY_PASSWORD')
// param extraSettings = { Mail__Smtp__Host: 'smtp.example.org', Mail__FromAddress: 'noreply@example.org' }
// param extraSecrets = { Mail__Smtp__Password: readEnvironmentVariable('AISPA_SMTP_PASSWORD') }
