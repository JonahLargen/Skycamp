using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;

namespace Skycamp.ApiService.Features.ProjectManagement.GetAllAccessProjects;

public sealed class GetAllAccessProjectsEndpoint : MessageEndpoint<GetAllAccessProjectsRequest, GetAllAccessProjectsResponse, GetAllAccessProjectsQuery, GetAllAccessProjectsResult>
{
    public override void Configure()
    {
        Get("/projectmanagement/workspaces/{WorkspaceId}/all-access-projects");
        Version(1);

        Description(b =>
        {
            b.WithName("GetAllAccessProjectsV1");
        });

        Summary(s =>
        {
            s.Summary = "Gets all-access projects in a workspace that the user can join.";
            s.Description = "Retrieves the all-access projects of the workspace that the user is not already a member of, one page at a time.";
        });
    }

    public override GetAllAccessProjectsQuery MapToMessage(GetAllAccessProjectsRequest r)
    {
        return new GetAllAccessProjectsQuery()
        {
            WorkspaceId = r.WorkspaceId,
            Limit = r.Limit ?? 100,
            Cursor = r.Cursor
        };
    }

    public override GetAllAccessProjectsResponse MapFromResult(GetAllAccessProjectsResult e)
    {
        return new GetAllAccessProjectsResponse()
        {
            NextCursor = e.NextCursor,
            Projects = e.Projects.Select(p => new GetAllAccessProjectsResponseProject()
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description,
                Progress = p.Progress,
                CreatedUtc = p.CreatedUtc,
                ArchivedUtc = p.ArchivedUtc
            }).ToList()
        };
    }
}

public sealed record GetAllAccessProjectsRequest
{
    public Guid WorkspaceId { get; init; }
    public int? Limit { get; init; }
    public string? Cursor { get; init; }
}

public sealed record GetAllAccessProjectsResponse
{
    public List<GetAllAccessProjectsResponseProject> Projects { get; init; } = [];
    public string? NextCursor { get; init; }
}

public sealed record GetAllAccessProjectsResponseProject
{
    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public decimal Progress { get; init; }
    public DateTime CreatedUtc { get; init; }
    public DateTime? ArchivedUtc { get; init; }
}
