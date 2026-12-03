using Skycamp.ApiService.Data.ProjectManagement;
using Skycamp.Contracts.Events;

namespace Skycamp.Messaging.IntegrationTests.Infrastructure;

internal static class TestEvents
{
    private static readonly DateTime Start = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

    public static TodoCreatedEventV1 TodoCreated(Guid projectId, string text = "Launch", Guid? workspaceId = null, string? actorId = null, int minute = 0) => new()
    {
        EventId = Guid.CreateVersion7(),
        OccurredUtc = Start.AddMinutes(minute),
        WorkspaceId = workspaceId ?? Guid.NewGuid(),
        ProjectId = projectId,
        ProjectName = "Apollo",
        ActorUserId = actorId,
        ActorDisplayName = "Ada",
        TodoId = Guid.NewGuid(),
        Text = text
    };

    public static TodoMovedEventV1 TodoMoved(Guid projectId, string text, string? actorId, DateTime occurredUtc) => new()
    {
        EventId = Guid.CreateVersion7(),
        OccurredUtc = occurredUtc,
        WorkspaceId = Guid.NewGuid(),
        ProjectId = projectId,
        ProjectName = "Apollo",
        ActorUserId = actorId,
        ActorDisplayName = "Ada",
        TodoId = Guid.NewGuid(),
        Text = text,
        FromColumnId = Guid.NewGuid(),
        FromColumnName = "To do",
        ToColumnId = Guid.NewGuid(),
        ToColumnName = "Review",
        ChangedCompletion = false
    };

    public static TodoAssignedEventV1 TodoAssigned(Project project, string text, string? actorId, string assigneeId) => new()
    {
        EventId = Guid.CreateVersion7(),
        OccurredUtc = Start,
        WorkspaceId = project.WorkspaceId,
        ProjectId = project.Id,
        ProjectName = project.Name,
        ActorUserId = actorId,
        ActorDisplayName = "Ada",
        TodoId = Guid.NewGuid(),
        Text = text,
        AssigneeId = assigneeId,
        AssigneeDisplayName = "Grace"
    };

    public static ProjectArchivedEventV1 ProjectArchived(Project project, string? actorId) => new()
    {
        EventId = Guid.CreateVersion7(),
        OccurredUtc = Start,
        WorkspaceId = project.WorkspaceId,
        ProjectId = project.Id,
        ProjectName = project.Name,
        ActorUserId = actorId,
        ActorDisplayName = "Ada"
    };

    public static ProjectDeletedEventV1 ProjectDeleted(Guid workspaceId, Guid projectId, bool isAllAccess, params string[] memberIds) => new()
    {
        EventId = Guid.CreateVersion7(),
        OccurredUtc = Start,
        WorkspaceId = workspaceId,
        ProjectId = projectId,
        ProjectName = "Apollo",
        ActorDisplayName = "Ada",
        IsAllAccess = isAllAccess,
        MemberUserIds = memberIds
    };

    public static ProjectRoleChangedEventV1 ProjectRoleChanged(Project project, string? actorId, string userId) => new()
    {
        EventId = Guid.CreateVersion7(),
        OccurredUtc = Start,
        WorkspaceId = project.WorkspaceId,
        ProjectId = project.Id,
        ProjectName = project.Name,
        ActorUserId = actorId,
        ActorDisplayName = "Ada",
        UserId = userId,
        UserDisplayName = "Grace",
        OldRoleName = "Member",
        NewRoleName = "Admin"
    };

    public static WorkspaceRoleChangedEventV1 WorkspaceRoleChanged(Workspace workspace, string? actorId, string userId) => new()
    {
        EventId = Guid.CreateVersion7(),
        OccurredUtc = Start,
        WorkspaceId = workspace.Id,
        WorkspaceName = workspace.Name,
        ActorUserId = actorId,
        ActorDisplayName = "Ada",
        UserId = userId,
        OldRoleName = "Member",
        NewRoleName = "Admin"
    };

    public static CommentCreatedEventV1 CommentCreated(Project project, string? actorId, Guid commentId) => new()
    {
        EventId = Guid.CreateVersion7(),
        OccurredUtc = Start,
        WorkspaceId = project.WorkspaceId,
        ProjectId = project.Id,
        ProjectName = project.Name,
        ActorUserId = actorId,
        ActorDisplayName = "Ada",
        CommentId = commentId,
        TodoId = Guid.NewGuid(),
        TodoText = "Launch"
    };

    public static CommentEditedEventV1 CommentEdited(Project project, string? actorId, Guid commentId) => new()
    {
        EventId = Guid.CreateVersion7(),
        OccurredUtc = Start,
        WorkspaceId = project.WorkspaceId,
        ProjectId = project.Id,
        ProjectName = project.Name,
        ActorUserId = actorId,
        ActorDisplayName = "Ada",
        CommentId = commentId,
        TodoId = Guid.NewGuid(),
        TodoText = "Launch"
    };

    public static CommentDeletedEventV1 CommentDeleted(Project project, string? actorId) => new()
    {
        EventId = Guid.CreateVersion7(),
        OccurredUtc = Start,
        WorkspaceId = project.WorkspaceId,
        ProjectId = project.Id,
        ProjectName = project.Name,
        ActorUserId = actorId,
        ActorDisplayName = "Ada",
        CommentId = Guid.NewGuid(),
        TodoId = Guid.NewGuid(),
        TodoText = "Launch"
    };

    public static ProjectCreatedEventV1 ProjectCreated(Guid workspaceId, Guid projectId, bool isAllAccess = false, string? actorId = null) => new()
    {
        EventId = Guid.CreateVersion7(),
        OccurredUtc = Start,
        WorkspaceId = workspaceId,
        ProjectId = projectId,
        ProjectName = "Apollo",
        ActorUserId = actorId,
        ActorDisplayName = "Ada",
        IsAllAccess = isAllAccess
    };
}
