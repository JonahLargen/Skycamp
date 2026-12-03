using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.ProjectManagement.GetWorkspaceUsers;

public sealed class GetWorkspaceUsersEndpoint : MessageEndpoint<GetWorkspaceUsersRequest, GetWorkspaceUsersResponse, GetWorkspaceUsersQuery, GetWorkspaceUsersResult>
{
    public override void Configure()
    {
        Get("/projectmanagement/workspaces/{WorkspaceId}/users");
        Version(1);

        Description(b =>
        {
            b.WithName("GetWorkspaceUsersV1");
        });

        Summary(s =>
        {
            s.Summary = "Gets all users in a workspace.";
            s.Description = "Retrieves the list of all users and their roles within a workspace.";
        });
    }

    public override GetWorkspaceUsersQuery MapToMessage(GetWorkspaceUsersRequest r)
    {
        return new GetWorkspaceUsersQuery()
        {
            UserName = User.GetRequiredUserName(),
            WorkspaceId = r.WorkspaceId
        };
    }

    public override GetWorkspaceUsersResponse MapFromResult(GetWorkspaceUsersResult e)
    {
        return new GetWorkspaceUsersResponse()
        {
            Users = e.Users.Select(u => new GetWorkspaceUsersResponseUser()
            {
                UserId = u.UserId,
                UserName = u.UserName,
                DisplayName = u.DisplayName,
                Email = u.Email,
                AvatarUrl = u.AvatarUrl,
                RoleName = u.RoleName,
                JoinedUtc = u.JoinedUtc
            }).ToList()
        };
    }
}

public sealed record GetWorkspaceUsersRequest
{
    public Guid WorkspaceId { get; init; }
}

public sealed record GetWorkspaceUsersResponse
{
    public List<GetWorkspaceUsersResponseUser> Users { get; init; } = [];
}

public sealed record GetWorkspaceUsersResponseUser
{
    public required string UserId { get; init; }
    public string? UserName { get; init; }
    public string? DisplayName { get; init; }
    public string? Email { get; init; }
    public string? AvatarUrl { get; init; }
    public required string RoleName { get; init; }
    public DateTime JoinedUtc { get; init; }
}
