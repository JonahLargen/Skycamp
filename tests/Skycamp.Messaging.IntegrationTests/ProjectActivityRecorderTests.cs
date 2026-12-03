using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Skycamp.ApiService.Data.ProjectManagement;
using Skycamp.ApiService.Messaging;
using Skycamp.Contracts.Events;
using Skycamp.Messaging.IntegrationTests.Infrastructure;

namespace Skycamp.Messaging.IntegrationTests;

public sealed class ProjectActivityRecorderTests(ContainersFixture containers) : DatabaseTest(containers)
{
    [Fact]
    public async Task Every_event_type_is_recorded_with_the_time_it_occurred()
    {
        var user = await AddUserAsync("ada");
        var workspace = await AddWorkspaceAsync(user);
        var project = await AddProjectAsync(workspace, user);
        var template = TestEvents.TodoCreated(project.Id, "Launch", workspace.Id, user.Id);

        ProjectEvent[] events =
        [
            TestEvents.ProjectCreated(workspace.Id, project.Id, actorId: user.Id),
            template,
            new TodoCompletedEventV1 { EventId = Guid.CreateVersion7(), OccurredUtc = At(1), WorkspaceId = workspace.Id, ProjectId = project.Id, ProjectName = "Apollo", ActorUserId = user.Id, ActorDisplayName = "Ada", TodoId = template.TodoId, Text = "Launch" },
            new TodoUncompletedEventV1 { EventId = Guid.CreateVersion7(), OccurredUtc = At(2), WorkspaceId = workspace.Id, ProjectId = project.Id, ProjectName = "Apollo", ActorUserId = user.Id, ActorDisplayName = "Ada", TodoId = template.TodoId, Text = "Launch" },
            new TodoTextEditedEventV1 { EventId = Guid.CreateVersion7(), OccurredUtc = At(3), WorkspaceId = workspace.Id, ProjectId = project.Id, ProjectName = "Apollo", ActorUserId = user.Id, ActorDisplayName = "Ada", TodoId = template.TodoId, OldText = "Launch", NewText = "Land" },
            new TodoDueDateChangedEventV1 { EventId = Guid.CreateVersion7(), OccurredUtc = At(4), WorkspaceId = workspace.Id, ProjectId = project.Id, ProjectName = "Apollo", ActorUserId = user.Id, ActorDisplayName = "Ada", TodoId = template.TodoId, Text = "Land" },
            TestEvents.TodoMoved(project.Id, "Land", user.Id, At(5)),
            TestEvents.TodoAssigned(project, "Land", user.Id, user.Id),
            TestEvents.ProjectArchived(project, user.Id),
            TestEvents.CommentCreated(project, user.Id, Guid.NewGuid()),
            TestEvents.CommentDeleted(project, user.Id),
            TestEvents.ProjectRoleChanged(project, user.Id, user.Id),
            new TodoDeletedEventV1 { EventId = Guid.CreateVersion7(), OccurredUtc = At(5), WorkspaceId = workspace.Id, ProjectId = project.Id, ProjectName = "Apollo", ActorUserId = user.Id, ActorDisplayName = "Ada", TodoId = template.TodoId, Text = "Land" }
        ];

        foreach (var integrationEvent in events)
        {
            await RecordAsync(integrationEvent);
        }

        var activities = (await GetActivitiesAsync(project.Id)).ToDictionary(a => a.ActivityType);

        Assert.Equal(events.Length, activities.Count);
        Assert.Equal("Apollo", activities["ProjectCreated"].Message);
        Assert.Equal("Launch", activities["TodoCreated"].Message);
        Assert.Equal("Launch", activities["TodoCompleted"].Message);
        Assert.Equal("Launch", activities["TodoUncompleted"].Message);
        Assert.Equal("Land", activities["TodoTextEdited"].Message);
        Assert.Equal("Land", activities["TodoDueDateChanged"].Message);
        Assert.Equal("Land (Review)", activities["TodoMoved"].Message);
        Assert.Equal("Land (Grace)", activities["TodoAssigned"].Message);
        Assert.Equal("Apollo", activities["ProjectArchived"].Message);
        Assert.Equal("Grace (Admin)", activities["ProjectRoleChanged"].Message);
        Assert.Equal("Launch", activities["CommentCreated"].Message);
        Assert.Equal("Launch", activities["CommentDeleted"].Message);
        Assert.Equal("Land", activities["TodoDeleted"].Message);
        Assert.Equal(events[0].OccurredUtc, activities["ProjectCreated"].OccurredUtc);
        Assert.Equal(At(5), activities["TodoDeleted"].OccurredUtc);
        Assert.All(activities.Values, a =>
        {
            Assert.Equal(user.Id, a.UserId);
            Assert.Equal("Ada", a.UserDisplayName);
            Assert.Equal(user.AvatarUrl, a.UserAvatarUrl);
        });
    }

    [Fact]
    public async Task Comment_edits_deletions_and_moves_within_a_column_or_with_a_completion_are_not_recorded()
    {
        var (project, integrationEvent) = await ArrangeAsync();
        var moved = TestEvents.TodoMoved(project.Id, "Launch", integrationEvent.ActorUserId, At(1));

        await RecordAsync(moved with { ToColumnId = moved.FromColumnId });
        await RecordAsync(moved with { EventId = Guid.CreateVersion7(), ChangedCompletion = true });
        await RecordAsync(TestEvents.CommentEdited(project, integrationEvent.ActorUserId, Guid.NewGuid()));
        await RecordAsync(TestEvents.ProjectDeleted(project.WorkspaceId, project.Id, isAllAccess: false));

        Assert.Empty(await GetActivitiesAsync(project.Id));
    }

    [Fact]
    public async Task Repeated_event_is_recorded_once()
    {
        var (project, integrationEvent) = await ArrangeAsync();

        await RecordAsync(integrationEvent);
        await RecordAsync(integrationEvent);

        Assert.Single(await GetActivitiesAsync(project.Id));
    }

    [Fact]
    public async Task Concurrent_deliveries_of_one_event_are_recorded_once()
    {
        var (project, integrationEvent) = await ArrangeAsync();

        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => RecordAsync(integrationEvent)));

        Assert.Single(await GetActivitiesAsync(project.Id));
    }

    [Fact]
    public async Task Failed_side_effect_leaves_no_inbox_record()
    {
        var (project, integrationEvent) = await ArrangeAsync();
        var tooLong = integrationEvent with { ActorDisplayName = new string('x', 201) };

        await Assert.ThrowsAsync<DbUpdateException>(() => RecordAsync(tooLong));
        await RecordAsync(integrationEvent);

        Assert.Single(await GetActivitiesAsync(project.Id));
    }

    [Fact]
    public async Task Event_of_a_deleted_user_keeps_the_display_name()
    {
        var (project, integrationEvent) = await ArrangeAsync();

        await RecordAsync(integrationEvent with { ActorUserId = "deleted" });

        var activity = Assert.Single(await GetActivitiesAsync(project.Id));
        Assert.Null(activity.UserId);
        Assert.Equal("Ada", activity.UserDisplayName);
    }

    [Fact]
    public async Task Event_of_a_deleted_project_is_consumed_without_an_activity()
    {
        var integrationEvent = TestEvents.TodoCreated(Guid.NewGuid());

        await RecordAsync(integrationEvent);

        await using var dbContext = CreateDbContext();
        Assert.False(await dbContext.ProjectActivities.AnyAsync(Cancellation));
        Assert.True(await dbContext.InboxMessages.AnyAsync(m => m.MessageId == integrationEvent.EventId, Cancellation));
    }

    [Fact]
    public async Task Deleting_the_user_keeps_the_activity_and_deleting_the_project_removes_it()
    {
        var owner = await AddUserAsync("owner");
        var leaver = await AddUserAsync("leaver");
        var workspace = await AddWorkspaceAsync(owner);
        var project = await AddProjectAsync(workspace, owner);
        await RecordAsync(TestEvents.TodoCreated(project.Id, actorId: leaver.Id));

        await using var dbContext = CreateDbContext();
        await dbContext.Users.Where(u => u.Id == leaver.Id).ExecuteDeleteAsync(Cancellation);
        Assert.Null(Assert.Single(await GetActivitiesAsync(project.Id)).UserId);

        await dbContext.ProjectUsers.Where(u => u.ProjectId == project.Id).ExecuteDeleteAsync(Cancellation);
        await dbContext.Projects.Where(p => p.Id == project.Id).ExecuteDeleteAsync(Cancellation);
        Assert.Empty(await GetActivitiesAsync(project.Id));
    }

    private static DateTime At(int minute) => new(2026, 1, 2, 4, minute, 0, DateTimeKind.Utc);

    private async Task<(Project Project, TodoCreatedEventV1 Event)> ArrangeAsync()
    {
        var user = await AddUserAsync("ada");
        var workspace = await AddWorkspaceAsync(user);
        var project = await AddProjectAsync(workspace, user);

        return (project, TestEvents.TodoCreated(project.Id, workspaceId: workspace.Id, actorId: user.Id));
    }

    private async Task RecordAsync(ProjectEvent integrationEvent)
    {
        await using var dbContext = CreateDbContext();

        await new ProjectActivityRecorder(dbContext, TimeProvider.System, NullLogger<ProjectActivityRecorder>.Instance)
            .HandleAsync(integrationEvent, Cancellation);
    }

    private async Task<List<ProjectActivity>> GetActivitiesAsync(Guid projectId)
    {
        await using var dbContext = CreateDbContext();

        return await dbContext.ProjectActivities.AsNoTracking().Where(a => a.ProjectId == projectId).ToListAsync(Cancellation);
    }
}
