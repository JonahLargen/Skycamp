using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Http;

namespace Skycamp.ApiService.Features.ProjectManagement.GetProjectById;

public sealed class GetProjectByIdEndpoint : ConditionalGetEndpoint<GetProjectByIdRequest, GetProjectByIdResponse, GetProjectByIdQuery, GetProjectByIdResult>
{
    public override void Configure()
    {
        Get("/projectmanagement/workspaces/{WorkspaceId}/projects/{ProjectId}");
        Version(1);

        Description(b =>
        {
            b.WithName("GetProjectByIdV1");
        });

        Summary(s =>
        {
            s.Summary = "Gets a project by project ID.";
            s.Description = "Retrieves the details of a specific project within a workspace using the project ID.";
        });
    }

    protected override string VersionOf(GetProjectByIdResponse response) => response.Version;

    public override GetProjectByIdQuery MapToMessage(GetProjectByIdRequest r)
    {
        return new GetProjectByIdQuery()
        {
            WorkspaceId = r.WorkspaceId,
            ProjectId = r.ProjectId
        };
    }

    public override GetProjectByIdResponse MapFromResult(GetProjectByIdResult e)
    {
        return new GetProjectByIdResponse()
        {
            Id = e.Id,
            Version = EntityVersion.Format(e.RowVersion),
            Name = e.Name,
            Description = e.Description,
            RoleName = e.RoleName.ToString(),
            IsAllAccess = e.IsAllAccess,
            CreateUserId = e.CreateUserId,
            CreateUserDisplayName = e.CreateUserDisplayName,
            CreatedUtc = e.CreatedUtc,
            LastUpdatedUtc = e.LastUpdatedUtc,
            Progress = e.Progress,
            ArchivedUtc = e.ArchivedUtc,
            StartDate = e.StartDate,
            EndDate = e.EndDate,
            Users = e.Users.Select(u => new GetProjectByIdResponseUser()
            {
                Id = u.Id,
                UserName = u.UserName,
                DisplayName = u.DisplayName,
                RoleName = u.RoleName.ToString(),
                AvatarUrl = u.AvatarUrl
            }).ToList()
        };
    }
}

public sealed record GetProjectByIdRequest
{
    public Guid WorkspaceId { get; init; }
    public Guid ProjectId { get; init; }
}

public sealed record GetProjectByIdResponse
{
    public required Guid Id { get; init; }
    public required string Version { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public required string RoleName { get; init; }
    public required bool IsAllAccess { get; init; }
    public string? CreateUserId { get; init; }
    public string? CreateUserDisplayName { get; init; }
    public DateTime CreatedUtc { get; init; }
    public DateTime LastUpdatedUtc { get; init; }
    public required decimal Progress { get; set; }
    public DateTime? ArchivedUtc { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public List<GetProjectByIdResponseUser> Users { get; init; } = [];
}

public sealed record GetProjectByIdResponseUser
{
    public required string Id { get; init; }
    public string? UserName { get; init; }
    public string? DisplayName { get; init; }
    public required string RoleName { get; init; }
    public string? AvatarUrl { get; init; }
}
