using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Hubs;
using Skycamp.Contracts.Events;
using Skycamp.Contracts.Feed;
using Skycamp.Contracts.Serialization;

namespace Skycamp.ApiService.Messaging;

// Resolves the members for every event, so someone removed from a project gets nothing more even while their connection
// stays in the group. There is no inbox: a push cannot share a transaction, and clients drop repeats by EventId.
public sealed class FeedBroadcaster(ApplicationDbContext dbContext, IHubContext<FeedHub, IFeedClient> hubContext) : IEventConsumer<ProjectEvent>
{
    public async Task HandleAsync(ProjectEvent integrationEvent, CancellationToken cancellationToken)
    {
        var userIds = await GetRecipientsAsync(integrationEvent, cancellationToken);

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

        await hubContext.Clients.Groups(groups).ReceiveEvent(message);
    }

    private async Task<List<string>> GetRecipientsAsync(ProjectEvent integrationEvent, CancellationToken cancellationToken)
    {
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
}
