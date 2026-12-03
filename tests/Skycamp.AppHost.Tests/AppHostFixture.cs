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
                "--Auth0:Domain=tenant.example.test",
                "--Auth0:ClientId=client-id",
                "--Auth0:ClientSecret=client-secret",
                "--Auth0:Audience=https://api.example.test",
                "--Auth0:SuperUserEmail=admin@example.test",
                "--Auth0:SuperUserPassword=super-user-password"
            ],
            TestContext.Current.CancellationToken);
    }

    public ValueTask DisposeAsync() => _builder.DisposeAsync();
}
