using Microsoft.Extensions.Configuration;
using Skycamp.AppHost;

var builder = DistributedApplication.CreateBuilder(args);

// Containers live as long as the AppHost and data lives in volumes. Persistent containers are not proxied, so on hosts
// that drop connections to [::1] every client that resolves localhost stalls on them.
// Automated runs turn the volumes off so that they leave nothing behind and cannot see data from earlier runs.
var persistData = builder.Configuration.GetValue("PersistData", defaultValue: true);

var cache = builder.AddRedis("cache").WithImageTag("8.6.8");
var sql = builder.AddSqlServer("sqldb");

if (persistData)
{
    // Data protection keys and sign-in sessions live in Redis.
    cache.WithDataVolume()
        .WithRedisInsight(insight => insight.WithImageTag("3.4.2"));
    sql.WithDataVolume();
}

var db = sql.AddDatabase("database");

var serviceBus = builder.AddAzureServiceBus("messaging")
    .RunAsEmulator(config =>
    {
        config.WithImageTag("2.0.1");
        config.WithConfiguration(node =>
        {
            var userConfig = node["UserConfig"]!;
            var ns = userConfig["Namespaces"]![0]!;
            var topics = ns["Topics"]!.AsArray();

            foreach (var topic in topics)
            {
                if ((string)topic!["Name"]! == "outbox")
                {
                    var topicProperties = topic["Properties"]!;

                    topicProperties["RequiresDuplicateDetection"] = true;
                    topicProperties["DuplicateDetectionHistoryTimeWindow"] = "PT5M";
                    topicProperties["DefaultMessageTimeToLive"] = "PT1H";
                }
            }
        });
    });

// The emulator brings a second SQL Server.
foreach (var image in builder.Resources.SelectMany(r => r.Annotations.OfType<ContainerImageAnnotation>()).Where(i => i.Image == "mssql/server"))
{
    image.Tag = "2022-CU28-ubuntu-22.04";
}

var outboxTopic = serviceBus.AddServiceBusTopic("outbox");

// Sessions keep the events of one project in order. Changing this on an existing subscription requires recreating it.
outboxTopic.AddServiceBusSubscription("outbox-subscription-feed")
    .WithProperties(subscription =>
    {
        subscription.RequiresSession = true;
        subscription.MaxDeliveryCount = 10;
    });
outboxTopic.AddServiceBusSubscription("outbox-subscription-activity")
    .WithProperties(subscription =>
    {
        subscription.RequiresSession = true;
        subscription.MaxDeliveryCount = 10;
        subscription.DeadLetteringOnMessageExpiration = true;
    });
outboxTopic.AddServiceBusSubscription("outbox-subscription-notifications")
    .WithProperties(subscription =>
    {
        subscription.RequiresSession = true;
        subscription.MaxDeliveryCount = 10;
        subscription.DeadLetteringOnMessageExpiration = true;
    });

var webClientSecret = builder.AddParameter("web-client-secret", GeneratedSecret(), secret: true, persist: true);
var userSyncClientSecret = builder.AddParameter("user-sync-client-secret", GeneratedSecret(), secret: true, persist: true);

var keycloak = builder.AddSkycampKeycloak("keycloak", webClientSecret, userSyncClientSecret, persistData ? KeycloakExtensions.FixedPort : null);
var authority = keycloak.GetAuthority();

var migrations = builder.AddProject<Projects.Skycamp_MigrationService>("migrations")
    .WithReference(db, connectionName: "sqldb")
    .WaitFor(db);

var apiService = builder.AddProject<Projects.Skycamp_ApiService>("apiservice")
    .WithReference(db, connectionName: "sqldb")
    .WaitFor(db)
    .WaitForCompletion(migrations)
    .WithReference(cache)
    .WaitFor(cache)
    .WithReference(serviceBus)
    .WaitFor(serviceBus)
    .WaitFor(keycloak)
    .WithHttpHealthCheck("/health")
    .WithEnvironment("Authentication__Authority", authority)
    .WithEnvironment("Authentication__Audience", KeycloakExtensions.ApiAudience)
    .WithEnvironment("DashboardSignIn__ClientId", KeycloakExtensions.DashboardClientId);

apiService.WithUrl($"{apiService.GetBrowserEndpoint()}/hangfire", "Hangfire");

var web = builder.AddProject<Projects.Skycamp_Web>("webfrontend")
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health")
    .WithReference(cache)
    .WaitFor(cache)
    .WithReference(apiService)
    .WaitFor(apiService)
    .WaitFor(keycloak)
    .WithEnvironment("Authentication__Authority", authority)
    .WithEnvironment("Authentication__Audience", KeycloakExtensions.ApiAudience)
    .WithEnvironment("Authentication__LoginProvider", "keycloak")
    .WithEnvironment("Authentication__ClientId", KeycloakExtensions.WebClientId)
    .WithEnvironment("Authentication__ClientSecret", webClientSecret)
    .WithEnvironment("Authentication__ServiceClientId", KeycloakExtensions.UserSyncClientId)
    .WithEnvironment("Authentication__ServiceClientSecret", userSyncClientSecret);

// The Keycloak container only speaks HTTP.
if (builder.ExecutionContext.IsRunMode)
{
    apiService.WithEnvironment("Authentication__RequireHttpsMetadata", "false");
    web.WithEnvironment("Authentication__RequireHttpsMetadata", "false");
}

keycloak.WithClientUrl("SKYCAMP_WEB_URL", web);
keycloak.WithClientUrl("SKYCAMP_API_URL", apiService);

builder.Build().Run();

// The values are substituted into the realm JSON, which rules out special characters.
static GenerateParameterDefault GeneratedSecret() => new() { MinLength = 32, Special = false };
