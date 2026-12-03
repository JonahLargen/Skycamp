using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Networks;
using Testcontainers.MsSql;
using Testcontainers.Redis;
using Testcontainers.ServiceBus;

[assembly: AssemblyFixture(typeof(Skycamp.Messaging.IntegrationTests.Infrastructure.ContainersFixture))]

namespace Skycamp.Messaging.IntegrationTests.Infrastructure;

// The emulator keeps its state in SQL Server, so it shares the container that holds the test databases.
public sealed class ContainersFixture : IAsyncLifetime
{
    private const string SqlAlias = "sql";

    private readonly INetwork _network;
    private readonly MsSqlContainer _sql;
    private readonly RedisContainer _redis;
    private readonly ServiceBusContainer _serviceBus;

    public ContainersFixture()
    {
        _network = new NetworkBuilder().Build();
        _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-CU28-ubuntu-22.04")
            .WithNetwork(_network)
            .WithNetworkAliases(SqlAlias)
            .Build();
        _redis = new RedisBuilder("redis:8.6.8").Build();
        _serviceBus = new ServiceBusBuilder("mcr.microsoft.com/azure-messaging/servicebus-emulator:2.0.1")
            .WithAcceptLicenseAgreement(true)
            .WithMsSqlContainer(_network, _sql, SqlAlias)
            .WithConfig(Path.Combine(AppContext.BaseDirectory, "servicebus.json"))
            .Build();
    }

    public string SqlConnectionString => _sql.GetConnectionString();

    public string RedisConnectionString => _redis.GetConnectionString();

    public string ServiceBusConnectionString => _serviceBus.GetConnectionString();

    public async ValueTask InitializeAsync() =>
        await Task.WhenAll(_redis.StartAsync(TestContext.Current.CancellationToken), _serviceBus.StartAsync(TestContext.Current.CancellationToken));

    public async ValueTask DisposeAsync()
    {
        await _serviceBus.DisposeAsync();
        await _redis.DisposeAsync();
        await _sql.DisposeAsync();
        await _network.DisposeAsync();
    }
}
