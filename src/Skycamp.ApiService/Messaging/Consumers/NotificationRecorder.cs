using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Notifications;
using Skycamp.ApiService.Notifications;
using Skycamp.Contracts.Events;

namespace Skycamp.ApiService.Messaging;

// Decides who is told of an event. Nobody is told of what they did themselves or of something they can no longer see.
public sealed partial class NotificationRecorder(
    ApplicationDbContext dbContext,
    NotificationPusher pusher,
    TimeProvider timeProvider,
    ILogger<NotificationRecorder> logger) : IEventConsumer<IIntegrationEvent>
{
    public const string ConsumerName = "notifications";

    public async Task HandleAsync(IIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        if (await dbContext.IsAppliedAsync(integrationEvent.EventId, ConsumerName, cancellationToken))
        {
            LogDuplicate(integrationEvent.EventId);
            return;
        }

        var notifications = await CreateAsync(integrationEvent, cancellationToken);
        var now = timeProvider.GetUtcNow().UtcDateTime;

        foreach (var notification in notifications)
        {
            notification.Source ??= $"event:{integrationEvent.EventId:N}";
            notification.CreatedUtc = now;
        }

        dbContext.Notifications.AddRange(notifications);

        // A user deleted since the reads above fails on the foreign key, and the retry leaves them out.
        if (!await dbContext.SaveAppliedAsync(integrationEvent.EventId, ConsumerName, now, cancellationToken))
        {
            LogDuplicate(integrationEvent.EventId);
            return;
        }

        await pusher.PushAsync(notifications, cancellationToken);
    }

    private async Task<List<Notification>> CreateAsync(IIntegrationEvent integrationEvent, CancellationToken cancellationToken) => integrationEvent switch
    {
        TodoCreatedEventV1 { PrimaryAssigneeId: { } assigneeId } e =>
            await ForProjectAsync(e, NotificationType.TodoAssigned, assigneeId, e.Text, e.ProjectName, e.TodoId, cancellationToken),
        TodoAssignedEventV1 e =>
            await ForProjectAsync(e, NotificationType.TodoAssigned, e.AssigneeId, e.Text, e.ProjectName, e.TodoId, cancellationToken),
        ProjectArchivedEventV1 e =>
            await ForProjectAsync(e, NotificationType.ProjectArchived, recipientId: null, e.ProjectName, detail: null, todoId: null, cancellationToken),
        ProjectRoleChangedEventV1 e =>
            await ForProjectAsync(e, NotificationType.RoleChanged, e.UserId, e.ProjectName, e.NewRoleName, todoId: null, cancellationToken),
        CommentCreatedEventV1 e => await ForMentionsAsync(e, e.CommentId, e.TodoId, e.TodoText, cancellationToken),
        CommentEditedEventV1 e => await ForMentionsAsync(e, e.CommentId, e.TodoId, e.TodoText, cancellationToken),
        WorkspaceRoleChangedEventV1 e => await ForWorkspaceAsync(e, cancellationToken),
        _ => []
    };

    // Without a recipient it goes to every member.
    private async Task<List<Notification>> ForProjectAsync(
        ProjectEvent e, NotificationType type, string? recipientId, string subject, string? detail, Guid? todoId, CancellationToken cancellationToken)
    {
        var members = dbContext.ProjectUsers
            .Where(pu => pu.ProjectId == e.ProjectId && (recipientId == null || pu.UserId == recipientId))
            .Select(pu => pu.UserId);
        var userIds = await GetRecipientsAsync(members, type, e.ActorUserId, cancellationToken);

        return [.. userIds.Select(userId => new Notification
        {
            UserId = userId,
            Type = type,
            WorkspaceId = e.WorkspaceId,
            ProjectId = e.ProjectId,
            TodoId = todoId,
            ActorDisplayName = e.ActorDisplayName,
            Subject = subject,
            Detail = detail
        })];
    }

    private async Task<List<Notification>> ForWorkspaceAsync(WorkspaceRoleChangedEventV1 e, CancellationToken cancellationToken)
    {
        var members = dbContext.WorkspaceUsers.Where(wu => wu.WorkspaceId == e.WorkspaceId && wu.UserId == e.UserId).Select(wu => wu.UserId);
        var userIds = await GetRecipientsAsync(members, NotificationType.RoleChanged, e.ActorUserId, cancellationToken);

        return [.. userIds.Select(userId => new Notification
        {
            UserId = userId,
            Type = NotificationType.RoleChanged,
            WorkspaceId = e.WorkspaceId,
            ActorDisplayName = e.ActorDisplayName,
            Subject = e.WorkspaceName,
            Detail = e.NewRoleName
        })];
    }

    // Reads the mentions as they are now, so a comment that was deleted in the meantime notifies nobody. A user is told of
    // a comment once, whether the mention was there from the start or added by an edit.
    private async Task<List<Notification>> ForMentionsAsync(ProjectEvent e, Guid commentId, Guid todoId, string todoText, CancellationToken cancellationToken)
    {
        var source = $"mention:{commentId:N}";
        var members = dbContext.TodoCommentMentions
            .Where(m => m.CommentId == commentId
                && dbContext.ProjectUsers.Any(pu => pu.ProjectId == e.ProjectId && pu.UserId == m.UserId)
                && !dbContext.Notifications.Any(n => n.UserId == m.UserId && n.Source == source))
            .Select(m => m.UserId);
        var userIds = await GetRecipientsAsync(members, NotificationType.Mentioned, e.ActorUserId, cancellationToken);

        return [.. userIds.Select(userId => new Notification
        {
            UserId = userId,
            Type = NotificationType.Mentioned,
            Source = source,
            WorkspaceId = e.WorkspaceId,
            ProjectId = e.ProjectId,
            TodoId = todoId,
            ActorDisplayName = e.ActorDisplayName,
            Subject = todoText,
            Detail = e.ProjectName
        })];
    }

    private Task<List<string>> GetRecipientsAsync(IQueryable<string> members, NotificationType type, string? actorId, CancellationToken cancellationToken) => members
        .Where(id => id != actorId && !dbContext.NotificationPreferences.Any(p => p.UserId == id && p.Type == type && !p.IsEnabled))
        .ToListAsync(cancellationToken);

    [LoggerMessage(LogLevel.Debug, "Notifications for event {EventId} already exist")]
    private partial void LogDuplicate(Guid eventId);
}
