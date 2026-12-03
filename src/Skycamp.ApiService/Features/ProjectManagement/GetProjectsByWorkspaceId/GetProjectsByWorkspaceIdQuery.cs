using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;
using System.Linq.Expressions;

namespace Skycamp.ApiService.Features.ProjectManagement.GetProjectsByWorkspaceId;

public enum ProjectStatus
{
    All,
    Active,
    Archived
}

public enum ProjectSort
{
    Default,
    Name,
    Created,
    LastUpdated,
    EndDate
}

public sealed record GetProjectsByWorkspaceIdQuery : IQuery<GetProjectsByWorkspaceIdResult>
{
    public required Guid WorkspaceId { get; init; }
    public ProjectStatus Status { get; init; }
    public bool? IsFavorite { get; init; }
    public string? Search { get; init; }
    public ProjectSort Sort { get; init; }
    public bool IsDescending { get; init; }
}

public sealed class GetProjectsByWorkspaceIdQueryValidator : AbstractValidator<GetProjectsByWorkspaceIdQuery>
{
    public GetProjectsByWorkspaceIdQueryValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.Status)
            .IsInEnum();

        RuleFor(x => x.Sort)
            .IsInEnum();

        RuleFor(x => x.IsDescending)
            .Equal(false)
            .When(x => x.Sort == ProjectSort.Default)
            .WithMessage("The default sort cannot be reversed");

        RuleFor(x => x.Search)
            .MaximumLength(100);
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

        var memberships = dbContext.ProjectUsers.Where(pu => pu.UserId == user.Id && pu.Project.WorkspaceId == workspace.Id);

        var projects = await Sort(Filter(memberships, query), query)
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
                Users = pu.Project.Users.OrderBy(u => u.User.DisplayName).ThenBy(u => u.UserId).Select(u => new GetProjectsByWorkspaceIdResultItemUser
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

    private static IQueryable<ProjectUser> Filter(IQueryable<ProjectUser> memberships, GetProjectsByWorkspaceIdQuery query)
    {
        if (query.Status != ProjectStatus.All)
        {
            var isArchived = query.Status == ProjectStatus.Archived;
            memberships = memberships.Where(pu => pu.Project.ArchivedUtc.HasValue == isArchived);
        }

        if (query.IsFavorite is not null)
        {
            memberships = memberships.Where(pu => pu.IsFavorite == query.IsFavorite);
        }

        if (query.Search is not null)
        {
            memberships = memberships.Where(pu => pu.Project.Name.Contains(query.Search) || pu.Project.Description!.Contains(query.Search));
        }

        return memberships;
    }

    private static IOrderedQueryable<ProjectUser> Sort(IQueryable<ProjectUser> memberships, GetProjectsByWorkspaceIdQuery query)
    {
        var sorted = query.Sort switch
        {
            ProjectSort.Name => By(pu => pu.Project.Name),
            ProjectSort.Created => By(pu => pu.Project.CreatedUtc),
            ProjectSort.LastUpdated => By(pu => pu.Project.LastUpdatedUtc),
            ProjectSort.EndDate => By(pu => pu.Project.EndDate ?? DateOnly.MaxValue),
            _ => memberships.OrderBy(pu => pu.Project.ArchivedUtc.HasValue).ThenByDescending(pu => pu.IsFavorite).ThenBy(pu => pu.Project.Name)
        };

        return sorted.ThenBy(pu => pu.ProjectId);

        IOrderedQueryable<ProjectUser> By<TKey>(Expression<Func<ProjectUser, TKey>> key) =>
            query.IsDescending ? memberships.OrderByDescending(key) : memberships.OrderBy(key);
    }
}
