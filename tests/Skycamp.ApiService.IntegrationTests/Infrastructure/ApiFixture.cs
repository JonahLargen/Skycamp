using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Respawn;
using Respawn.Graph;
using Skycamp.ApiService.Data;
using Testcontainers.MsSql;
using Testcontainers.Redis;

namespace Skycamp.ApiService.IntegrationTests.Infrastructure;

public sealed class ApiFixture : IAsyncLifetime
{
    public const string RedisImage = "redis:8.6.8";

    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-CU28-ubuntu-22.04").Build();
    private readonly RedisContainer _redis = new RedisBuilder(RedisImage).Build();
    private Respawner _respawner = null!;
    private string _connectionString = null!;

    public ApiFactory Factory { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        var ct = TestContext.Current.CancellationToken;

        await Task.WhenAll(_container.StartAsync(ct), _redis.StartAsync(ct));

        _connectionString = new SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            InitialCatalog = "skycamp"
        }.ConnectionString;

        await using (var db = CreateDbContext())
        {
            await db.Database.MigrateAsync(ct);
        }

        Factory = CreateFactory();

        // Starting the host creates the Hangfire schema.
        _ = Factory.Server;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);

        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.SqlServer,
            SchemasToExclude = ["HangFire"],
            TablesToIgnore =
            [
                new Table("dbo", "__EFMigrationsHistory"),
                new Table("dbo", "DataProtectionKeys"),
                new Table("projectmgmt", "ProjectRoles"),
                new Table("projectmgmt", "WorkspaceRoles")
            ]
        });
    }

    public ApiFactory CreateFactory(
        string? redis = null, Action<IServiceCollection>? configure = null, Dictionary<string, string>? settings = null) =>
        new(_connectionString, redis ?? _redis.GetConnectionString(), configure, settings);

    public async Task ResetAsync()
    {
        Factory.ServiceBus.Sent.Clear();
        Factory.Interference.Reset();
        Factory.Recorder.Reset();

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await _respawner.ResetAsync(connection);
    }

    public ApplicationDbContext CreateDbContext()
    {
        return new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(_connectionString)
            .Options);
    }

    public async ValueTask DisposeAsync()
    {
        if (Factory is not null)
        {
            await Factory.DisposeAsync();
        }

        await _redis.DisposeAsync();
        await _container.DisposeAsync();
    }
}
