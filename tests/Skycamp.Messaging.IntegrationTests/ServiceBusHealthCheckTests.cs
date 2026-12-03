using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Skycamp.ApiService.Common.Operations;
using Skycamp.ApiService.Messaging;
using Skycamp.Messaging.IntegrationTests.Infrastructure;

namespace Skycamp.Messaging.IntegrationTests;

public sealed class ServiceBusHealthCheckTests(ContainersFixture containers)
{
    [Fact]
    public async Task Reachable_topic_is_healthy()
    {
        Assert.Equal(HealthStatus.Healthy, await CheckAsync(MessagingEntities.OutboxTopic));
    }

    [Fact]
    public async Task Missing_topic_is_an_error()
    {
        await Assert.ThrowsAsync<ServiceBusException>(() => CheckAsync("missing"));
    }

    private async Task<HealthStatus> CheckAsync(string topic)
    {
        await using var client = new ServiceBusClient(containers.ServiceBusConnectionString, new ServiceBusClientOptions
        {
            RetryOptions = { MaxRetries = 0 }
        });
        await using var sender = client.CreateSender(topic);

        var result = await new ServiceBusHealthCheck(sender).CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken);

        return result.Status;
    }
}
