using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.GetProjectsByWorkspaceId;

public sealed record GetProjectsByWorkspaceIdQuery : IQuery<GetProjectsByWorkspaceIdResult>
{
    public required Guid WorkspaceId { get; init; }
}

public sealed class GetProjectsByWorkspaceIdQueryValidator : AbstractValidator<GetProjectsByWorkspaceIdQuery>
{
    public GetProjectsByWorkspaceIdQueryValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();
    }
}

public sealed record GetProjectsByWorkspaceIdResult
{
    public required List<GetProjectsByWorkspaceIdResultItem> Projects { get; init; }
}

public sealed record GetProjectsByWorkspaceIdResultItem
{
    public required Guid Id { get; init; }
    public required byte[] RowVersion { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public required Role RoleName { get; init; }
    public bool IsAllAccess { get; init; }
    public string? CreateUserId { get; init; }
    public string? CreateUserDisplayName { get; init; }
    public DateTime CreatedUtc { get; init; }
    public DateTime LastUpdatedUtc { get; init; }
    public required decimal Progress { get; set; }
    public DateTime? ArchivedUtc { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public bool IsFavorite { get; set; }
    public required List<GetProjectsByWorkspaceIdResultItemUser> Users { get; init; }
}

public sealed record GetProjectsByWorkspaceIdResultItemUser
{
    public required string Id { get; init; }
    public string? UserName { get; init; }
    public string? DisplayName { get; init; }
    public required Role RoleName { get; init; }
    public string? AvatarUrl { get; init; }
}

public sealed class GetProjectsByWorkspaceIdQueryHandler(ApplicationDbContext dbContext, AccessGuard access) : IQueryHandler<GetProjectsByWorkspaceIdQuery, GetProjectsByWorkspaceIdResult>
{
    public async Task<GetProjectsByWorkspaceIdResult> ExecuteAsync(GetProjectsByWorkspaceIdQuery query, CancellationToken ct = default)
    {
        var (workspace, _, user) = await access.RequireWorkspaceAsync(query.WorkspaceId, Permission.ViewWorkspace, ct);

        var projects = await dbContext.ProjectUsers
            .Where(pu => pu.UserId == user.Id && pu.Project.WorkspaceId == workspace.Id)
            .OrderBy(pu => pu.Project.ArchivedUtc.HasValue)
            .ThenByDescending(pu => pu.IsFavorite)
            .ThenBy(pu => pu.Project.Name)
            .Select(pu => new GetProjectsByWorkspaceIdResultItem
            {
                Id = pu.Project.Id,
                RowVersion = pu.Project.RowVersion,
                Name = pu.Project.Name,
                Description = pu.Project.Description,
                RoleName = pu.RoleName,
                IsAllAccess = pu.Project.IsAllAccess,
                CreateUserId = pu.Project.CreateUserId,
                CreateUserDisplayName = pu.Project.CreateUser.DisplayName,
                CreatedUtc = pu.Project.CreatedUtc,
                LastUpdatedUtc = pu.Project.LastUpdatedUtc,
                Progress = pu.Project.Progress,
                ArchivedUtc = pu.Project.ArchivedUtc,
                StartDate = pu.Project.StartDate,
                EndDate = pu.Project.EndDate,
                IsFavorite = pu.IsFavorite,
                Users = pu.Project.Users.Select(u => new GetProjectsByWorkspaceIdResultItemUser
                {
                    Id = u.User.Id,
                    UserName = u.User.UserName,
                    DisplayName = u.User.DisplayName,
                    RoleName = u.RoleName,
                    AvatarUrl = u.User.AvatarUrl
                }).ToList()
            })
            .ToListAsync(ct);

        return new GetProjectsByWorkspaceIdResult
        {
            Projects = projects
        };
    }
}
