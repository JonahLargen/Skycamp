using Aspire.Hosting.Azure;
using Microsoft.Extensions.Logging.Abstractions;

namespace Skycamp.AppHost.Tests;

public sealed class AppModelTests(AppHostFixture fixture)
{
    [Theory]
    [InlineData("cache", typeof(RedisResource))]
    [InlineData("sqldb", typeof(SqlServerServerResource))]
    [InlineData("database", typeof(SqlServerDatabaseResource))]
    [InlineData("messaging", typeof(AzureServiceBusResource))]
    [InlineData("keycloak", typeof(ContainerResource))]
    [InlineData("migrations", typeof(ProjectResource))]
    [InlineData("apiservice", typeof(ProjectResource))]
    [InlineData("webfrontend", typeof(ProjectResource))]
    public void Model_contains_resource(string name, Type type)
    {
        Assert.IsAssignableFrom(type, GetResource(name));
    }

    [Fact]
    public void Outbox_topic_has_a_subscription_per_consumer()
    {
        var topic = Assert.Single(fixture.Resources.OfType<AzureServiceBusTopicResource>());
        var subscriptions = fixture.Resources.OfType<AzureServiceBusSubscriptionResource>().ToList();

        Assert.Equal("outbox", topic.Name);
        Assert.Equal("messaging", topic.Parent.Name);
        Assert.All(subscriptions, s => Assert.Same(topic, s.Parent));
        Assert.Equal(["outbox-subscription-activity", "outbox-subscription-feed", "outbox-subscription-notifications"], subscriptions.Select(s => s.Name).Order());
        Assert.All(subscriptions, s => Assert.True(s.RequiresSession));
    }

    [Fact]
    public void Service_bus_runs_as_emulator()
    {
        var serviceBus = Assert.IsType<AzureServiceBusResource>(GetResource("messaging"));

        Assert.True(serviceBus.IsEmulator);
    }

    [Theory]
    [InlineData("migrations", "ConnectionStrings__sqldb", "{database.connectionString}")]
    [InlineData("apiservice", "ConnectionStrings__sqldb", "{database.connectionString}")]
    [InlineData("apiservice", "ConnectionStrings__cache", "{cache.connectionString}")]
    [InlineData("apiservice", "ConnectionStrings__messaging", "{messaging.connectionString}")]
    [InlineData("webfrontend", "ConnectionStrings__cache", "{cache.connectionString}")]
    [InlineData("webfrontend", "services__apiservice__http__0", "{apiservice.bindings.http.url}")]
    public async Task Project_receives_reference(string project, string variable, string expected)
    {
        var environment = await GetEnvironmentAsync(project);

        Assert.Equal(expected, environment[variable]);
    }

    [Theory]
    [InlineData("apiservice", new[] { "cache", "database", "keycloak", "migrations", "messaging" })]
    [InlineData("webfrontend", new[] { "apiservice", "cache", "keycloak" })]
    public void Project_waits_for_dependencies(string project, string[] expected)
    {
        var waits = GetResource(project).Annotations.OfType<WaitAnnotation>().Select(w => w.Resource.Name).ToHashSet();

        Assert.Superset(expected.ToHashSet(), waits);
    }

    [Fact]
    public void Api_waits_for_migrations_to_complete()
    {
        var wait = Assert.Single(
            GetResource("apiservice").Annotations.OfType<WaitAnnotation>(),
            w => w.Resource.Name == "migrations");

        Assert.Equal(WaitType.WaitForCompletion, wait.WaitType);
    }

    [Theory]
    [InlineData("apiservice")]
    [InlineData("webfrontend")]
    public async Task Project_receives_identity_provider_settings(string project)
    {
        var environment = await GetEnvironmentAsync(project);

        Assert.Equal("{keycloak.bindings.http.url}/realms/skycamp", environment["Authentication__Authority"]);
        Assert.Equal("skycamp-api", environment["Authentication__Audience"]);
    }

    [Fact]
    public async Task Client_secrets_are_only_passed_to_the_web_frontend_and_the_identity_provider()
    {
        var api = await GetEnvironmentAsync("apiservice");
        var web = await GetEnvironmentAsync("webfrontend");
        var keycloak = await GetEnvironmentAsync("keycloak");

        Assert.Equal("{web-client-secret.value}", web["Authentication__ClientSecret"]);
        Assert.Equal("{user-sync-client-secret.value}", web["Authentication__ServiceClientSecret"]);
        Assert.Equal("{web-client-secret.value}", keycloak["SKYCAMP_WEB_CLIENT_SECRET"]);
        Assert.Equal("{user-sync-client-secret.value}", keycloak["SKYCAMP_USER_SYNC_CLIENT_SECRET"]);
        Assert.DoesNotContain(api.Values, value => value.Contains("secret", StringComparison.Ordinal));
    }

    [Fact]
    public void Every_parameter_can_be_generated()
    {
        Assert.All(fixture.Resources.OfType<ParameterResource>(), parameter => Assert.NotNull(parameter.Default));
    }

    [Fact]
    public void Container_images_are_pinned()
    {
        var images = fixture.Resources.SelectMany(r => r.Annotations.OfType<ContainerImageAnnotation>()).ToList();

        Assert.Equal(6, images.Count);
        // The messaging tests run against the same version.
        Assert.Equal("2.0.1", Assert.Single(images, i => i.Image == "azure-messaging/servicebus-emulator").Tag);
        Assert.All(images, image => Assert.Matches(@"^(\d+\.\d+\.\d+|\d{4}-CU\d+-ubuntu-\d+\.\d+)$", $"{image.Tag}"));
    }

    [Fact]
    public void Only_the_web_frontend_is_exposed_externally()
    {
        var external = fixture.Resources
            .Where(r => r.Annotations.OfType<EndpointAnnotation>().Any(e => e.IsExternal))
            .Select(r => r.Name);

        Assert.Equal(["webfrontend"], external);
    }

    private IResource GetResource(string name) => Assert.Single(fixture.Resources, r => r.Name == name);

    // Publish mode yields manifest expressions, which identify the referenced resource without resolving it.
    private async Task<Dictionary<string, string>> GetEnvironmentAsync(string name)
    {
        var configuration = await ExecutionConfigurationBuilder.Create(GetResource(name))
            .WithEnvironmentVariablesConfig()
            .BuildAsync(
                new DistributedApplicationExecutionContext(DistributedApplicationOperation.Publish),
                NullLogger.Instance,
                TestContext.Current.CancellationToken);

        return configuration.EnvironmentVariables.ToDictionary();
    }
}
