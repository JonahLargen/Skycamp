using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Skycamp.Web.Services;
using System.Net;
using System.Net.Sockets;

namespace Skycamp.Web.Tests.Support;

// A feed hub that can go away and come back at the same address.
public sealed class FeedServer : IAsyncDisposable
{
    private readonly int _port = FindFreePort();
    private int _attempts;
    private WebApplication? _server;

    public string Url => $"http://127.0.0.1:{_port}";

    // How often connections have tried again.
    public int Attempts => _attempts;

    public FeedConnection CreateConnection()
    {
        var policy = new ImmediateRetryPolicy(this);
        var connection = new HubConnectionBuilder()
            .WithUrl($"{Url}/hubs/feed")
            .WithAutomaticReconnect(policy)
            .Build();

        return new FeedConnection(connection, policy, NullLogger<FeedConnection>.Instance);
    }

    public async Task StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls(Url);
        builder.Services.AddSignalR();
        _server = builder.Build();
        _server.MapHub<TestHub>("/hubs/feed");

        await _server.StartAsync(TestContext.Current.CancellationToken);
    }

    public async Task StopAsync()
    {
        if (_server is not null)
        {
            await _server.DisposeAsync();
            _server = null;
        }
    }

    public async ValueTask DisposeAsync() => await StopAsync();

    private static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();

        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private sealed class TestHub : Hub
    {
        public Task JoinProject(Guid projectId) => Groups.AddToGroupAsync(Context.ConnectionId, $"{projectId}");

        public Task JoinNotifications() => Groups.AddToGroupAsync(Context.ConnectionId, "notifications");

        public Task JoinWorkspace(Guid workspaceId) => throw new HubException($"{Context.ConnectionId} does not have access to {workspaceId}.");
    }

    private sealed class ImmediateRetryPolicy(FeedServer server) : IRetryPolicy
    {
        public TimeSpan? NextRetryDelay(RetryContext retryContext)
        {
            Interlocked.Increment(ref server._attempts);

            return TimeSpan.FromMilliseconds(10);
        }
    }
}
