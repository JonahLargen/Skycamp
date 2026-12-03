using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Skycamp.ApiService.Configuration;
using Skycamp.ApiService.Data.Notifications;
using Skycamp.ApiService.Data.ProjectManagement;
using Skycamp.ApiService.Messaging;
using Skycamp.ApiService.Notifications;
using Skycamp.Contracts.Events;
using Skycamp.Messaging.IntegrationTests.Infrastructure;

namespace Skycamp.Messaging.IntegrationTests;

public sealed class NotificationRecorderTests(ContainersFixture containers) : DatabaseTest(containers)
{
    private ServiceProvider _services = null!;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();

        var services = new ServiceCollection().AddLogging().AddSingleton<NotificationPusher>();
        services.AddFeedHub(Containers.RedisConnectionString);
        _services = services.BuildServiceProvider();
    }

    [Fact]
    public async Task Assignee_is_notified()
    {
        var (ada, grace, _, project) = await ArrangeAsync();
        var created = TestEvents.TodoCreated(project.Id, "Launch", project.WorkspaceId, ada) with { PrimaryAssigneeId = grace };

        await RecordAsync(created);
        await RecordAsync(TestEvents.TodoAssigned(project, "Land", ada, grace));

        var notifications = await GetAsync();
        Assert.Equal(["Land", "Launch"], notifications.Select(n => n.Subject).Order());
        Assert.All(notifications, n =>
        {
            Assert.Equal((grace, NotificationType.TodoAssigned), (n.UserId, n.Type));
            Assert.Equal(("Apollo", "Ada"), (n.Detail, n.ActorDisplayName));
            Assert.Equal((project.WorkspaceId, project.Id), (n.WorkspaceId, n.ProjectId));
            Assert.Null(n.ReadUtc);
        });
        Assert.Contains(notifications, n => n.TodoId == created.TodoId);
    }

    [Fact]
    public async Task Members_are_notified_of_an_archived_project()
    {
        var (ada, grace, linus, project) = await ArrangeAsync();

        await RecordAsync(TestEvents.ProjectArchived(project, ada));

        Assert.Equal(new[] { grace, linus }.Order(), (await GetAsync()).Select(n => n.UserId).Order());
    }

    [Fact]
    public async Task User_is_notified_of_a_new_role()
    {
        var (ada, grace, _, project) = await ArrangeAsync();

        await RecordAsync(TestEvents.ProjectRoleChanged(project, ada, grace));
        await RecordAsync(TestEvents.WorkspaceRoleChanged(new() { Id = project.WorkspaceId, Name = "Space" }, ada, grace));

        var notifications = await GetAsync();
        Assert.Equal(["Apollo", "Space"], notifications.Select(n => n.Subject).Order());
        Assert.All(notifications, n => Assert.Equal((grace, NotificationType.RoleChanged, "Admin"), (n.UserId, n.Type, n.Detail)));
    }

    [Fact]
    public async Task Nobody_is_notified_of_their_own_actions()
    {
        var (ada, _, _, project) = await ArrangeAsync();

        await RecordAsync(TestEvents.TodoCreated(project.Id, "Launch", project.WorkspaceId, ada) with { PrimaryAssigneeId = ada });
        await RecordAsync(TestEvents.ProjectRoleChanged(project, ada, ada));

        Assert.Empty(await GetAsync());
    }

    [Fact]
    public async Task Former_members_are_not_notified()
    {
        var (ada, grace, _, project) = await ArrangeAsync();
        await using (var dbContext = CreateDbContext())
        {
            await dbContext.ProjectUsers.Where(u => u.UserId == grace).ExecuteDeleteAsync(Cancellation);
            await dbContext.WorkspaceUsers.Where(u => u.UserId == grace).ExecuteDeleteAsync(Cancellation);
        }

        await RecordAsync(TestEvents.TodoAssigned(project, "Launch", ada, grace));
        await RecordAsync(TestEvents.ProjectRoleChanged(project, ada, grace));
        await RecordAsync(TestEvents.WorkspaceRoleChanged(new() { Id = project.WorkspaceId, Name = "Space" }, ada, grace));

        Assert.Empty(await GetAsync());
    }

    [Fact]
    public async Task Disabled_types_are_left_out()
    {
        var (ada, grace, linus, project) = await ArrangeAsync();
        await using (var dbContext = CreateDbContext())
        {
            dbContext.NotificationPreferences.Add(new() { UserId = grace, Type = NotificationType.ProjectArchived, IsEnabled = false });
            dbContext.NotificationPreferences.Add(new() { UserId = linus, Type = NotificationType.ProjectArchived, IsEnabled = true });
            await dbContext.SaveChangesAsync(Cancellation);
        }

        await RecordAsync(TestEvents.ProjectArchived(project, ada));
        await RecordAsync(TestEvents.TodoAssigned(project, "Launch", ada, grace));

        Assert.Equal(
            new[] { (linus, NotificationType.ProjectArchived), (grace, NotificationType.TodoAssigned) }.Order(),
            (await GetAsync()).Select(n => (n.UserId, n.Type)).Order());
    }

    [Fact]
    public async Task Repeated_and_concurrent_deliveries_notify_once()
    {
        var (ada, _, _, project) = await ArrangeAsync();
        var archived = TestEvents.ProjectArchived(project, ada);

        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => RecordAsync(archived)));
        await RecordAsync(archived);

        Assert.Equal(2, (await GetAsync()).Count);
    }

    [Fact]
    public async Task Mentioned_members_are_notified_once_per_comment()
    {
        var (ada, grace, linus, project) = await ArrangeAsync();
        var former = await AddUserAsync("former");
        var comment = await AddCommentAsync(project, ada, ada, grace, former.Id);

        await RecordAsync(TestEvents.CommentCreated(project, ada, comment));
        Assert.Equal([grace], (await GetAsync()).Select(n => n.UserId));

        await using (var dbContext = CreateDbContext())
        {
            dbContext.TodoCommentMentions.Add(new() { CommentId = comment, UserId = linus });
            await dbContext.SaveChangesAsync(Cancellation);
        }

        await RecordAsync(TestEvents.CommentEdited(project, ada, comment));

        var notifications = await GetAsync();
        Assert.Equal(new[] { grace, linus }.Order(), notifications.Select(n => n.UserId).Order());
        Assert.All(notifications, n => Assert.Equal((NotificationType.Mentioned, "Launch", "Apollo"), (n.Type, n.Subject, n.Detail)));
    }

    [Fact]
    public async Task Comment_deleted_in_the_meantime_notifies_nobody()
    {
        var (ada, grace, _, project) = await ArrangeAsync();
        var comment = await AddCommentAsync(project, ada, grace);
        await using (var dbContext = CreateDbContext())
        {
            await dbContext.TodoCommentMentions.ExecuteDeleteAsync(Cancellation);
        }

        await RecordAsync(TestEvents.CommentCreated(project, ada, comment));

        Assert.Empty(await GetAsync());
    }

    // The activity consumer handles the same events under another name.
    [Fact]
    public async Task Consumers_have_separate_inboxes()
    {
        var (ada, grace, _, project) = await ArrangeAsync();
        var assigned = TestEvents.TodoAssigned(project, "Launch", ada, grace);
        await using (var dbContext = CreateDbContext())
        {
            await new ProjectActivityRecorder(dbContext, TimeProvider.System, NullLogger<ProjectActivityRecorder>.Instance).HandleAsync(assigned, Cancellation);
        }

        await RecordAsync(assigned);

        Assert.Single(await GetAsync());
    }

    public override async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();
        await base.DisposeAsync();
    }

    private async Task<(string Ada, string Grace, string Linus, ApiService.Data.ProjectManagement.Project Project)> ArrangeAsync()
    {
        var (ada, grace, linus) = (await AddUserAsync("ada"), await AddUserAsync("grace"), await AddUserAsync("linus"));
        var workspace = await AddWorkspaceAsync(ada, grace, linus);

        return (ada.Id, grace.Id, linus.Id, await AddProjectAsync(workspace, ada, grace, linus));
    }

    private async Task<Guid> AddCommentAsync(ApiService.Data.ProjectManagement.Project project, string authorId, params string[] mentions)
    {
        await using var dbContext = CreateDbContext();
        dbContext.Attach(project);
        var columns = BoardColumn.CreateDefaults(project);
        dbContext.AddRange(columns);
        var comment = new TodoComment
        {
            Todo = new Todo { Project = project, Column = columns[0], Rank = "80000000", Text = "Launch", CreateUserId = authorId },
            AuthorId = authorId,
            Body = "Look",
            Mentions = [.. mentions.Select(id => new TodoCommentMention { UserId = id })]
        };
        dbContext.Add(comment);
        await dbContext.SaveChangesAsync(Cancellation);

        return comment.Id;
    }

    private async Task RecordAsync(IIntegrationEvent integrationEvent)
    {
        await using var dbContext = CreateDbContext();

        await new NotificationRecorder(
            dbContext, _services.GetRequiredService<NotificationPusher>(), TimeProvider.System, NullLogger<NotificationRecorder>.Instance)
            .HandleAsync(integrationEvent, Cancellation);
    }

    private async Task<List<Notification>> GetAsync()
    {
        await using var dbContext = CreateDbContext();

        return await dbContext.Notifications.AsNoTracking().ToListAsync(Cancellation);
    }
}
