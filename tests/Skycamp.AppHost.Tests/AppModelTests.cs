using Aspire.Hosting.Azure;
using Microsoft.Extensions.Logging.Abstractions;

namespace Skycamp.AppHost.Tests;

public sealed class AppModelTests(AppHostFixture fixture)
{
    [Theory]
    [InlineData("cache", typeof(RedisResource))]
    [InlineData("sqldb", typeof(SqlServerServerResource))]
    [InlineData("database", typeof(SqlServerDatabaseResource))]
    [InlineData("sbemulatorns", typeof(AzureServiceBusResource))]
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
        Assert.Equal("sbemulatorns", topic.Parent.Name);
        Assert.All(subscriptions, s => Assert.Same(topic, s.Parent));
        Assert.Equal(["outbox-subscription-activity", "outbox-subscription-feed"], subscriptions.Select(s => s.Name).Order());
        Assert.All(subscriptions, s => Assert.True(s.RequiresSession));
    }

    [Fact]
    public void Service_bus_runs_as_emulator()
    {
        var serviceBus = Assert.IsType<AzureServiceBusResource>(GetResource("sbemulatorns"));

        Assert.True(serviceBus.IsEmulator);
    }

    [Theory]
    [InlineData("apiservice", "ConnectionStrings__sqldb", "{database.connectionString}")]
    [InlineData("apiservice", "ConnectionStrings__cache", "{cache.connectionString}")]
    [InlineData("apiservice", "ConnectionStrings__sbemulatorns", "{sbemulatorns.connectionString}")]
    [InlineData("webfrontend", "ConnectionStrings__cache", "{cache.connectionString}")]
    [InlineData("webfrontend", "services__apiservice__http__0", "{apiservice.bindings.http.url}")]
    public async Task Project_receives_reference(string project, string variable, string expected)
    {
        var environment = await GetEnvironmentAsync(project);

        Assert.Equal(expected, environment[variable]);
    }

    [Theory]
    [InlineData("apiservice", new[] { "cache", "database", "sbemulatorns" })]
    [InlineData("webfrontend", new[] { "apiservice" })]
    public void Project_waits_for_dependencies(string project, string[] expected)
    {
        var waits = GetResource(project).Annotations.OfType<WaitAnnotation>().Select(w => w.Resource.Name).ToHashSet();

        Assert.Superset(expected.ToHashSet(), waits);
    }

    [Theory]
    [InlineData("apiservice")]
    [InlineData("webfrontend")]
    public async Task Project_receives_identity_provider_settings(string project)
    {
        var environment = await GetEnvironmentAsync(project);

        Assert.Equal("tenant.example.test", environment["Auth0__Domain"]);
        Assert.Equal("client-id", environment["Auth0__ClientId"]);
        Assert.Equal("client-secret", environment["Auth0__ClientSecret"]);
        Assert.Equal("https://api.example.test", environment["Auth0__Audience"]);
    }

    [Fact]
    public async Task Super_user_credentials_are_only_passed_to_the_web_frontend()
    {
        var api = await GetEnvironmentAsync("apiservice");
        var web = await GetEnvironmentAsync("webfrontend");

        Assert.Equal("admin@example.test", web["Auth0__SuperUserEmail"]);
        Assert.Equal("super-user-password", web["Auth0__SuperUserPassword"]);
        Assert.DoesNotContain(api.Keys, key => key.StartsWith("Auth0__SuperUser", StringComparison.Ordinal));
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
    private async Task<Dictionary<string, string>> GetEnvironmentAsync(string project)
    {
        var configuration = await ExecutionConfigurationBuilder.Create(GetResource(project))
            .WithEnvironmentVariablesConfig()
            .BuildAsync(
                new DistributedApplicationExecutionContext(DistributedApplicationOperation.Publish),
                NullLogger.Instance,
                TestContext.Current.CancellationToken);

        return configuration.EnvironmentVariables.ToDictionary();
    }
}
