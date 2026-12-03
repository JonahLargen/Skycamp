using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Http;

namespace Skycamp.ApiService.Features.ProjectManagement.GetWorkspaces;

public sealed class GetWorkspacesEndpoint : MessageEndpoint<GetWorkspacesRequest, GetWorkspacesResponse, GetWorkspacesQuery, GetWorkspacesResult>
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
            s.Summary = "Get workspaces";
            s.Description = "Retrieves the workspaces the caller belongs to, one page at a time.";
        });
    }

    public override GetWorkspacesResponse MapFromResult(GetWorkspacesResult e)
    {
        return new GetWorkspacesResponse
        {
            NextCursor = e.NextCursor,
            Workspaces = e.Workspaces.Select(w => new GetWorkspacesResponseItem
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

    public override GetWorkspacesQuery MapToMessage(GetWorkspacesRequest r)
    {
        return new GetWorkspacesQuery
        {
            Limit = r.Limit ?? 100,
            Cursor = r.Cursor
        };
    }
}

public sealed record GetWorkspacesRequest
{
    public int? Limit { get; init; }
    public string? Cursor { get; init; }
}

public sealed record GetWorkspacesResponse
{
    public required List<GetWorkspacesResponseItem> Workspaces { get; init; }
    public string? NextCursor { get; init; }
}

public sealed record GetWorkspacesResponseItem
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
