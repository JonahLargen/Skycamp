using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Http;

namespace Skycamp.ApiService.Features.ProjectManagement.GetProjectsByWorkspaceId;

public sealed class GetProjectsByWorkspaceIdEndpoint : MessageEndpoint<GetProjectsByWorkspaceIdRequest, GetProjectsByWorkspaceIdResponse, GetProjectsByWorkspaceIdQuery, GetProjectsByWorkspaceIdResult>
{
    public override void Configure()
    {
        Get("/projectmanagement/workspaces/{WorkspaceId}/projects");
        Version(1);

        Description(b =>
        {
            b.WithName("GetProjectsByWorkspaceIdV1");
        });

        Summary(s =>
        {
            s.Summary = "Get projects by workspace ID";
            s.Description = "Retrieves the projects of a workspace that the caller belongs to, one page at a time.";
        });
    }

    public override GetProjectsByWorkspaceIdQuery MapToMessage(GetProjectsByWorkspaceIdRequest r)
    {
        return new GetProjectsByWorkspaceIdQuery()
        {
            WorkspaceId = r.WorkspaceId,
            Status = r.Status ?? ProjectStatus.All,
            IsFavorite = r.IsFavorite,
            Search = string.IsNullOrWhiteSpace(r.Search) ? null : r.Search.Trim(),
            Sort = r.Sort ?? ProjectSort.Default,
            IsDescending = r.Order == ProjectSortOrder.Desc,
            Limit = r.Limit ?? 100,
            Cursor = r.Cursor
        };
    }

    public override GetProjectsByWorkspaceIdResponse MapFromResult(GetProjectsByWorkspaceIdResult e)
    {
        return new GetProjectsByWorkspaceIdResponse
        {
            NextCursor = e.NextCursor,
            Projects = e.Projects.Select(w => new GetProjectsByWorkspaceIdResponseItem
            {
                Id = w.Id,
                Version = EntityVersion.Format(w.RowVersion),
                Name = w.Name,
                Description = w.Description,
                RoleName = w.RoleName.ToString(),
                IsAllAccess = w.IsAllAccess,
                CreateUserId = w.CreateUserId,
                CreateUserDisplayName = w.CreateUserDisplayName,
                CreatedUtc = w.CreatedUtc,
                LastUpdatedUtc = w.LastUpdatedUtc,
                Progress = w.Progress,
                ArchivedUtc = w.ArchivedUtc,
                StartDate = w.StartDate,
                EndDate = w.EndDate,
                IsFavorite = w.IsFavorite,
                Users = w.Users.Select(u => new GetProjectsByWorkspaceIdResponseUser
                {
                    Id = u.Id,
                    UserName = u.UserName,
                    DisplayName = u.DisplayName,
                    RoleName = u.RoleName.ToString(),
                    AvatarUrl = u.AvatarUrl
                }).ToList()
            }).ToList()
        };
    }
}

public sealed record GetProjectsByWorkspaceIdRequest
{
    public Guid WorkspaceId { get; init; }
    public ProjectStatus? Status { get; init; }
    public bool? IsFavorite { get; init; }
    public string? Search { get; init; }
    public ProjectSort? Sort { get; init; }
    public ProjectSortOrder? Order { get; init; }
    public int? Limit { get; init; }
    public string? Cursor { get; init; }
}

public sealed record GetProjectsByWorkspaceIdResponse
{
    public required List<GetProjectsByWorkspaceIdResponseItem> Projects { get; init; }
    public string? NextCursor { get; init; }
}

public sealed record GetProjectsByWorkspaceIdResponseItem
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
    public bool IsFavorite { get; set; }
    public required List<GetProjectsByWorkspaceIdResponseUser> Users { get; init; }
}

public sealed record GetProjectsByWorkspaceIdResponseUser
{
    public required string Id { get; init; }
    public string? UserName { get; init; }
    public string? DisplayName { get; init; }
    public required string RoleName { get; init; }
    public string? AvatarUrl { get; init; }
}

public enum ProjectSortOrder
{
    Asc,
    Desc
}
