[assembly: AssemblyFixture(typeof(Skycamp.AppHost.Tests.AppHostFixture))]

namespace Skycamp.AppHost.Tests;

// Runs the AppHost up to the point where it builds the application. Nothing starts, so no container runtime is needed.
public sealed class AppHostFixture : IAsyncLifetime
{
    private IDistributedApplicationTestingBuilder _builder = null!;

    public IReadOnlyList<IResource> Resources => [.. _builder.Resources];

    public async ValueTask InitializeAsync()
    {
        _builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Skycamp_AppHost>(
            [
                "--Parameters:sqldb-password=not-a-secret",
                "--Parameters:cache-password=not-a-secret",
                "--Parameters:web-client-secret=not-a-secret",
                "--Parameters:user-sync-client-secret=not-a-secret",
                "--Parameters:keycloak-admin-password=not-a-secret"
            ],
            TestContext.Current.CancellationToken);
    }

    public ValueTask DisposeAsync() => _builder.DisposeAsync();
}
