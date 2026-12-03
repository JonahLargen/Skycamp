using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.Contracts.Feed;

namespace Skycamp.ApiService.Hubs;

[Authorize]
public sealed class FeedHub(ApplicationDbContext dbContext, ILookupNormalizer normalizer) : Hub<IFeedClient>
{
    // Receives events of the workspace's projects that the caller is a member of.
    public async Task JoinWorkspace(Guid workspaceId)
    {
        var userName = GetUserName();

        var userId = await dbContext.WorkspaceUsers
            .Where(wu => wu.WorkspaceId == workspaceId && wu.User.NormalizedUserName == userName)
            .Select(wu => wu.UserId)
            .FirstOrDefaultAsync(Context.ConnectionAborted)
            ?? throw new HubException("You do not have access to this workspace.");

        await Groups.AddToGroupAsync(Context.ConnectionId, FeedGroups.Workspace(workspaceId, userId), Context.ConnectionAborted);
    }

    public async Task JoinProject(Guid projectId)
    {
        var userName = GetUserName();

        var userId = await dbContext.ProjectUsers
            .Where(pu => pu.ProjectId == projectId && pu.User.NormalizedUserName == userName)
            .Select(pu => pu.UserId)
            .FirstOrDefaultAsync(Context.ConnectionAborted)
            ?? throw new HubException("You do not have access to this project.");

        await Groups.AddToGroupAsync(Context.ConnectionId, FeedGroups.Project(projectId, userId), Context.ConnectionAborted);
    }

    // Receives the caller's own notifications.
    public async Task JoinNotifications()
    {
        var userName = GetUserName();

        var userId = await dbContext.Users
            .Where(u => u.NormalizedUserName == userName)
            .Select(u => u.Id)
            .FirstOrDefaultAsync(Context.ConnectionAborted)
            ?? throw new HubException("You have no Skycamp user yet.");

        await Groups.AddToGroupAsync(Context.ConnectionId, FeedGroups.User(userId), Context.ConnectionAborted);
    }

    private string GetUserName()
    {
        return normalizer.NormalizeName(Context.User?.GetUserName()) ?? throw new HubException("The access token has no subject.");
    }
}
