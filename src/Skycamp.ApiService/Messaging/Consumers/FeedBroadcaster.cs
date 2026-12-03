using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Hubs;
using Skycamp.Contracts.Events;
using Skycamp.Contracts.Feed;
using Skycamp.Contracts.Serialization;

namespace Skycamp.ApiService.Messaging;

// Resolves the members for every event, so someone removed from a project gets nothing more even while their connection
// stays in the group. There is no inbox: a push cannot share a transaction, and clients drop repeats by EventId. A push
// that fails is dropped, because retries would hold up the project and end in the dead letter queue while Redis is down.
public sealed partial class FeedBroadcaster(
    ApplicationDbContext dbContext,
    IHubContext<FeedHub, IFeedClient> hubContext,
    ILogger<FeedBroadcaster> logger) : IEventConsumer<ProjectEvent>
{
    public async Task HandleAsync(ProjectEvent integrationEvent, CancellationToken cancellationToken)
    {
        var userIds = await GetRecipientsAsync(integrationEvent, cancellationToken);

        if (integrationEvent is ProjectDeletedEventV1 deleted)
        {
            // Meant for this class, and not everyone in the workspace may see who the members were.
            integrationEvent = deleted with { MemberUserIds = [] };
        }

        if (userIds.Count == 0)
        {
            return;
        }

        var groups = userIds
            .SelectMany(userId => new[]
            {
                FeedGroups.Project(integrationEvent.ProjectId, userId),
                FeedGroups.Workspace(integrationEvent.WorkspaceId, userId)
            })
            .ToList();

        var message = new FeedMessage(
            integrationEvent.EventId,
            IntegrationEventSerializer.GetTypeName(integrationEvent.GetType()),
            IntegrationEventSerializer.Serialize(integrationEvent));

        try
        {
            await hubContext.Clients.Groups(groups).ReceiveEvent(message).WaitAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogDropped(exception, integrationEvent.EventId);
        }
    }

    private async Task<List<string>> GetRecipientsAsync(ProjectEvent integrationEvent, CancellationToken cancellationToken)
    {
        if (integrationEvent is ProjectDeletedEventV1 deleted)
        {
            return await GetRecipientsOfDeletionAsync(deleted, cancellationToken);
        }

        var members = dbContext.ProjectUsers
            .Where(pu => pu.ProjectId == integrationEvent.ProjectId)
            .Select(pu => pu.UserId);

        // Everyone in the workspace can see and join an all access project, so its creation goes to all of them.
        if (integrationEvent is ProjectCreatedEventV1 { IsAllAccess: true })
        {
            members = members.Union(dbContext.WorkspaceUsers
                .Where(wu => wu.WorkspaceId == integrationEvent.WorkspaceId)
                .Select(wu => wu.UserId));
        }

        return await members.ToListAsync(cancellationToken);
    }

    // Only workspace members can belong to a project, unless the workspace is gone as well.
    private async Task<List<string>> GetRecipientsOfDeletionAsync(ProjectDeletedEventV1 deleted, CancellationToken cancellationToken)
    {
        var workspaceMembers = await dbContext.WorkspaceUsers
            .Where(wu => wu.WorkspaceId == deleted.WorkspaceId)
            .Select(wu => wu.UserId)
            .ToListAsync(cancellationToken);

        return workspaceMembers switch
        {
            [] => [.. deleted.MemberUserIds],
            _ when deleted.IsAllAccess => workspaceMembers,
            _ => [.. workspaceMembers.Intersect(deleted.MemberUserIds)]
        };
    }

    [LoggerMessage(LogLevel.Warning, "Event {EventId} was not pushed to the live feed")]
    private partial void LogDropped(Exception exception, Guid eventId);
}
