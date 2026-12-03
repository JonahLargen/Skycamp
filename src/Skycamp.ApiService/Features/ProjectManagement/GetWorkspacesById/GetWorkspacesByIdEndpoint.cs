using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Http;

namespace Skycamp.ApiService.Features.ProjectManagement.GetWorkspacesById;

public sealed class GetWorkspacesByIdEndpoint : MessageEndpointWithoutRequest<GetWorkspacesByIdResponse, GetWorkspacesByIdQuery, GetWorkspacesByIdResult>
{
    public override void Configure()
    {
        Get("/projectmanagement/workspaces");
        Version(1);

        Description(b =>
        {
            b.WithName("GetWorkspacesV1");
        });

        Summary(s =>
        {
            s.Summary = "Get all workspaces";
            s.Description = "Retrieves all workspaces accessible to the user.";
        });
    }

    public override GetWorkspacesByIdResponse MapFromResult(GetWorkspacesByIdResult e)
    {
        return new GetWorkspacesByIdResponse
        {
            Workspaces = e.Workspaces.Select(w => new GetWorkspacesByIdResponseItem
            {
                Id = w.Id,
                Version = EntityVersion.Format(w.RowVersion),
                Name = w.Name,
                Description = w.Description,
                RoleName = w.RoleName.ToString(),
                CreateUserId = w.CreateUserId,
                CreateUserDisplayName = w.CreateUserDisplayName,
                CreatedUtc = w.CreatedUtc,
                LastUpdatedUtc = w.LastUpdatedUtc,
                MemberCount = w.MemberCount
            }).ToList()
        };
    }

    public override GetWorkspacesByIdQuery MapToMessage()
    {
        return new GetWorkspacesByIdQuery();
    }
}

public sealed record GetWorkspacesByIdResponse
{
    public required List<GetWorkspacesByIdResponseItem> Workspaces { get; init; }
}

public sealed record GetWorkspacesByIdResponseItem
{
    public required Guid Id { get; init; }
    public required string Version { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public required string RoleName { get; init; }
    public string? CreateUserId { get; init; }
    public string? CreateUserDisplayName { get; init; }
    public DateTime CreatedUtc { get; init; }
    public DateTime LastUpdatedUtc { get; init; }
    public int MemberCount { get; init; }
}
