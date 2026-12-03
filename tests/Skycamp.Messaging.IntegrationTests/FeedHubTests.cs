using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Configuration;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;
using Skycamp.ApiService.Data.Notifications;
using Skycamp.ApiService.Hubs;
using Skycamp.ApiService.Messaging;
using Skycamp.ApiService.Notifications;
using Skycamp.Contracts.Events;
using Skycamp.Contracts.Feed;
using Skycamp.Messaging.IntegrationTests.Infrastructure;
using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Threading.Channels;

namespace Skycamp.Messaging.IntegrationTests;

public sealed class FeedHubTests(ContainersFixture containers) : DatabaseTest(containers)
{
    private WebApplication _app = null!;
    private WebApplication _replica = null!;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();

        _app = await StartAsync();
        _replica = await StartAsync();
    }

    private async Task<WebApplication> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(ConnectionString));
        builder.Services.AddSingleton<ILookupNormalizer, SubjectNormalizer>();
        builder.Services.AddFeedHub(Containers.RedisConnectionString);
        builder.Services.AddAuthorization();
        builder.Services.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, BearerIsUserName>("test", null);
        builder.Services.AddScoped<FeedBroadcaster>();
        builder.Services.AddSingleton<NotificationPusher>();

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapHub<FeedHub>("/hubs/feed");
        await app.StartAsync(Cancellation);

        return app;
    }

    [Fact]
    public async Task Anonymous_connection_is_refused()
    {
        await using var connection = CreateConnection(userName: null);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => connection.StartAsync(Cancellation));

        Assert.Equal(HttpStatusCode.Unauthorized, exception.StatusCode);
    }

    [Fact]
    public async Task Only_members_can_join()
    {
        var (_, project, _) = await ArrangeAsync();
        var workspaceId = project.WorkspaceId;
        await AddUserAsync("stranger");
        await using var stranger = await ConnectAsync("stranger");

        await Assert.ThrowsAsync<HubException>(() => stranger.Connection.InvokeAsync("JoinProject", project.Id, Cancellation));
        await Assert.ThrowsAsync<HubException>(() => stranger.Connection.InvokeAsync("JoinWorkspace", workspaceId, Cancellation));
        await Assert.ThrowsAsync<HubException>(() => stranger.Connection.InvokeAsync("JoinProject", Guid.NewGuid(), Cancellation));
    }

    [Fact]
    public async Task Workspace_membership_does_not_open_a_project()
    {
        var owner = await AddUserAsync("owner");
        var colleague = await AddUserAsync("colleague");
        var workspace = await AddWorkspaceAsync(owner, colleague);
        var hidden = await AddProjectAsync(workspace, owner);
        var visible = await AddProjectAsync(workspace, owner, colleague);
        await using var client = await ConnectAsync("colleague");
        await Assert.ThrowsAsync<HubException>(() => client.Connection.InvokeAsync("JoinProject", hidden.Id, Cancellation));
        await client.Connection.InvokeAsync("JoinWorkspace", workspace.Id, Cancellation);

        await BroadcastAsync(TestEvents.TodoCreated(hidden.Id, "hidden", workspace.Id));
        await BroadcastAsync(TestEvents.ProjectCreated(workspace.Id, hidden.Id));
        var expected = TestEvents.TodoCreated(visible.Id, "visible", workspace.Id);
        await BroadcastAsync(expected);

        Assert.Equal(expected.EventId, (await client.ReceiveAsync()).EventId);
    }

    [Fact]
    public async Task Event_goes_only_to_connections_that_joined()
    {
        var (owner, project, _) = await ArrangeAsync();
        var other = await AddProjectAsync(new() { Id = project.WorkspaceId }, owner);
        await using var joined = await ConnectAsync("owner");
        await using var joinedOther = await ConnectAsync("owner");
        await joined.Connection.InvokeAsync("JoinProject", project.Id, Cancellation);
        await joinedOther.Connection.InvokeAsync("JoinProject", other.Id, Cancellation);

        var first = TestEvents.TodoCreated(project.Id, workspaceId: project.WorkspaceId);
        var second = TestEvents.TodoCreated(other.Id, workspaceId: project.WorkspaceId);
        await BroadcastAsync(first);
        await BroadcastAsync(second);

        var message = await joined.ReceiveAsync();
        Assert.Equal(first.EventId, message.EventId);
        Assert.Equal("todo.created.v1", message.Type);
        Assert.Equal(second.EventId, (await joinedOther.ReceiveAsync()).EventId);
        Assert.False(joined.HasMessage);
    }

    [Fact]
    public async Task Removed_member_gets_nothing_more_on_an_open_connection()
    {
        var (owner, project, member) = await ArrangeAsync();
        var stillVisible = await AddProjectAsync(new() { Id = project.WorkspaceId }, owner, member);
        await using var client = await ConnectAsync("member");
        await client.Connection.InvokeAsync("JoinProject", project.Id, Cancellation);
        await client.Connection.InvokeAsync("JoinWorkspace", project.WorkspaceId, Cancellation);
        await client.Connection.InvokeAsync("JoinProject", stillVisible.Id, Cancellation);

        await using (var dbContext = CreateDbContext())
        {
            await dbContext.ProjectUsers.Where(u => u.ProjectId == project.Id && u.UserId == member.Id).ExecuteDeleteAsync(Cancellation);
        }

        await BroadcastAsync(TestEvents.TodoCreated(project.Id, "secret", project.WorkspaceId));
        var expected = TestEvents.TodoCreated(stillVisible.Id, "visible", project.WorkspaceId);
        await BroadcastAsync(expected);

        Assert.Equal(expected.EventId, (await client.ReceiveAsync()).EventId);
    }

    [Fact]
    public async Task Creation_of_an_all_access_project_reaches_the_workspace()
    {
        var (_, project, _) = await ArrangeAsync();
        await using var client = await ConnectAsync("member");
        await client.Connection.InvokeAsync("JoinWorkspace", project.WorkspaceId, Cancellation);
        var created = TestEvents.ProjectCreated(project.WorkspaceId, Guid.NewGuid(), isAllAccess: true);

        await BroadcastAsync(created);

        Assert.Equal(created.EventId, (await client.ReceiveAsync()).EventId);
    }

    [Fact]
    public async Task Deletion_of_a_restricted_project_reaches_only_its_former_members()
    {
        var (owner, project, _) = await ArrangeAsync();
        await using var former = await ConnectAsync("owner");
        await using var other = await ConnectAsync("member");
        await former.Connection.InvokeAsync("JoinWorkspace", project.WorkspaceId, Cancellation);
        await other.Connection.InvokeAsync("JoinWorkspace", project.WorkspaceId, Cancellation);
        var restricted = TestEvents.ProjectDeleted(project.WorkspaceId, Guid.NewGuid(), isAllAccess: false, owner.Id);
        var open = TestEvents.ProjectDeleted(project.WorkspaceId, Guid.NewGuid(), isAllAccess: true, owner.Id);

        await BroadcastAsync(restricted);
        await BroadcastAsync(open);

        var message = await former.ReceiveAsync();
        Assert.Equal(restricted.EventId, message.EventId);
        Assert.DoesNotContain(owner.Id, message.Payload, StringComparison.Ordinal);
        Assert.Equal(open.EventId, (await former.ReceiveAsync()).EventId);
        Assert.Equal(open.EventId, (await other.ReceiveAsync()).EventId);
    }

    [Fact]
    public async Task Event_reaches_connections_on_another_replica()
    {
        var (_, project, _) = await ArrangeAsync();
        await using var local = await ConnectAsync("owner");
        await using var remote = await ConnectAsync("member", _replica);
        await local.Connection.InvokeAsync("JoinProject", project.Id, Cancellation);
        await remote.Connection.InvokeAsync("JoinProject", project.Id, Cancellation);
        var expected = TestEvents.TodoCreated(project.Id, workspaceId: project.WorkspaceId);

        await BroadcastAsync(expected);

        Assert.Equal(expected.EventId, (await local.ReceiveAsync()).EventId);
        Assert.Equal(expected.EventId, (await remote.ReceiveAsync()).EventId);
    }

    [Fact]
    public async Task Notification_reaches_only_its_user_on_every_replica()
    {
        var (owner, _, member) = await ArrangeAsync();
        await using var local = await ConnectAsync("owner");
        await using var remote = await ConnectAsync("owner", _replica);
        await using var other = await ConnectAsync("member");
        await using var notJoined = await ConnectAsync("owner");
        await Task.WhenAll(new[] { local, remote, other }.Select(c => c.Connection.InvokeAsync("JoinNotifications", Cancellation)));
        var expected = NewNotification(owner);

        await PushAsync(NewNotification(member), expected);

        Assert.Equal(expected.Id, (await local.ReceiveNotificationAsync()).Id);
        Assert.Equal(expected.Id, (await remote.ReceiveNotificationAsync()).Id);
        Assert.NotEqual(expected.Id, (await other.ReceiveNotificationAsync()).Id);
        Assert.False(notJoined.HasNotification);
    }

    [Fact]
    public async Task User_who_is_not_synced_cannot_join_notifications()
    {
        await using var stranger = await ConnectAsync("nobody");

        await Assert.ThrowsAsync<HubException>(() => stranger.Connection.InvokeAsync("JoinNotifications", Cancellation));
    }

    [Fact]
    public async Task Failed_push_is_not_an_error()
    {
        var owner = await AddUserAsync("owner");
        var services = new ServiceCollection().AddLogging().AddSingleton<NotificationPusher>();
        services.AddFeedHub("127.0.0.1:1,connectTimeout=200,asyncTimeout=200");
        await using var provider = services.BuildServiceProvider();

        await provider.GetRequiredService<NotificationPusher>().PushAsync([NewNotification(owner)], Cancellation);
    }

    private static Notification NewNotification(ApplicationUser user) =>
        new() { Id = Guid.NewGuid(), UserId = user.Id, Type = NotificationType.TodoAssigned, Subject = "Launch" };

    private Task PushAsync(params Notification[] notifications) =>
        _app.Services.GetRequiredService<NotificationPusher>().PushAsync(notifications, Cancellation);

    [Fact]
    public async Task Event_is_dropped_while_redis_is_unreachable()
    {
        var (_, project, _) = await ArrangeAsync();
        var services = new ServiceCollection().AddLogging().AddScoped<FeedBroadcaster>();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(ConnectionString));
        services.AddFeedHub("127.0.0.1:1,connectTimeout=200,asyncTimeout=200");
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<FeedBroadcaster>()
            .HandleAsync(TestEvents.TodoCreated(project.Id, workspaceId: project.WorkspaceId), Cancellation);
    }

    public override async ValueTask DisposeAsync()
    {
        await _replica.DisposeAsync();
        await _app.DisposeAsync();
        await base.DisposeAsync();
    }

    private async Task<(ApplicationUser Owner, ApiService.Data.ProjectManagement.Project Project, ApplicationUser Member)> ArrangeAsync()
    {
        var owner = await AddUserAsync("owner");
        var member = await AddUserAsync("member");
        var workspace = await AddWorkspaceAsync(owner, member);

        return (owner, await AddProjectAsync(workspace, owner, member), member);
    }

    private async Task BroadcastAsync(ProjectEvent integrationEvent)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<FeedBroadcaster>().HandleAsync(integrationEvent, Cancellation);
    }

    private HubConnection CreateConnection(string? userName, WebApplication? app = null) => new HubConnectionBuilder()
        .WithUrl($"{(app ?? _app).Urls.Single()}/hubs/feed", options => options.AccessTokenProvider = () => Task.FromResult(userName))
        .Build();

    private async Task<FeedClient> ConnectAsync(string userName, WebApplication? app = null)
    {
        var client = new FeedClient(CreateConnection(userName, app));
        await client.Connection.StartAsync(Cancellation);

        return client;
    }

    private sealed class FeedClient : IAsyncDisposable
    {
        private readonly Channel<FeedMessage> _messages = Channel.CreateUnbounded<FeedMessage>();
        private readonly Channel<NotificationMessage> _notifications = Channel.CreateUnbounded<NotificationMessage>();

        public FeedClient(HubConnection connection)
        {
            Connection = connection;
            connection.On<FeedMessage>(nameof(IFeedClient.ReceiveEvent), message => _messages.Writer.TryWrite(message));
            connection.On<NotificationMessage>(nameof(IFeedClient.ReceiveNotification), message => _notifications.Writer.TryWrite(message));
        }

        public HubConnection Connection { get; }

        public bool HasMessage => _messages.Reader.TryPeek(out _);

        public bool HasNotification => _notifications.Reader.TryPeek(out _);

        public async Task<NotificationMessage> ReceiveNotificationAsync()
        {
            return await _notifications.Reader.ReadAsync(Cancellation).AsTask().WaitAsync(TimeSpan.FromSeconds(30), Cancellation);
        }

        public async Task<FeedMessage> ReceiveAsync()
        {
            return await _messages.Reader.ReadAsync(Cancellation).AsTask().WaitAsync(TimeSpan.FromSeconds(30), Cancellation);
        }

        public ValueTask DisposeAsync() => Connection.DisposeAsync();
    }

    private sealed class BearerIsUserName(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var header = Request.Headers.Authorization.ToString();

            if (!header.StartsWith("Bearer ", StringComparison.Ordinal))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var identity = new ClaimsIdentity([new Claim("sub", header["Bearer ".Length..])], Scheme.Name);

            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
