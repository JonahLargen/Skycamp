using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Paging;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;
using System.Text.Json;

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
    public int Limit { get; init; } = 100;
    public string? Cursor { get; init; }

    public string Scope(string userId) => $"projects:{userId}:{JsonSerializer.Serialize(this with { Cursor = null, Limit = 0 })}";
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

        RuleFor(x => x.Limit)
            .InclusiveBetween(1, 100);
    }
}

public sealed record GetProjectsByWorkspaceIdResult
{
    public required List<GetProjectsByWorkspaceIdResultItem> Projects { get; init; }
    public string? NextCursor { get; init; }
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

public sealed record GetProjectsByWorkspaceIdPosition(
    bool IsArchived, bool IsFavorite, string Name, DateTime CreatedUtc, DateTime LastUpdatedUtc, DateOnly EndDate, Guid Id);

public sealed class GetProjectsByWorkspaceIdQueryHandler(ApplicationDbContext dbContext, AccessGuard access, CursorProtector cursors)
    : IQueryHandler<GetProjectsByWorkspaceIdQuery, GetProjectsByWorkspaceIdResult>
{
    public async Task<GetProjectsByWorkspaceIdResult> ExecuteAsync(GetProjectsByWorkspaceIdQuery query, CancellationToken ct = default)
    {
        var (workspace, _, user) = await access.RequireWorkspaceAsync(query.WorkspaceId, Permission.ViewWorkspace, ct);

        var scope = query.Scope(user.Id);
        var position = cursors.Unprotect<GetProjectsByWorkspaceIdPosition>(scope, query.Cursor);

        var memberships = dbContext.ProjectUsers.Where(pu => pu.UserId == user.Id && pu.Project.WorkspaceId == workspace.Id);

        var projects = await KeysetFor(query.Sort, position)
            .Apply(Filter(memberships, query), query.IsDescending, isFirstPage: position is null)
            .Take(query.Limit + 1)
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

        var page = projects.Take(query.Limit).ToList();

        return new GetProjectsByWorkspaceIdResult
        {
            Projects = page,
            NextCursor = projects.Count > page.Count ? cursors.Protect(scope, PositionOf(page[^1])) : null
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

    private static Keyset<ProjectUser> KeysetFor(ProjectSort sort, GetProjectsByWorkspaceIdPosition? position)
    {
        var keyset = new Keyset<ProjectUser>();

        keyset = sort switch
        {
            ProjectSort.Name => keyset.By(pu => pu.Project.Name, position?.Name ?? ""),
            ProjectSort.Created => keyset.By(pu => pu.Project.CreatedUtc, position?.CreatedUtc ?? default),
            ProjectSort.LastUpdated => keyset.By(pu => pu.Project.LastUpdatedUtc, position?.LastUpdatedUtc ?? default),
            ProjectSort.EndDate => keyset.By(pu => pu.Project.EndDate ?? DateOnly.MaxValue, position?.EndDate ?? default),
            _ => keyset
                .By(pu => pu.Project.ArchivedUtc != null, position?.IsArchived ?? false)
                .By(pu => !pu.IsFavorite, !(position?.IsFavorite ?? false))
                .By(pu => pu.Project.Name, position?.Name ?? "")
        };

        return keyset.By(pu => pu.ProjectId, position?.Id ?? default);
    }

    private static GetProjectsByWorkspaceIdPosition PositionOf(GetProjectsByWorkspaceIdResultItem project) => new(
        project.ArchivedUtc is not null,
        project.IsFavorite,
        project.Name,
        project.CreatedUtc,
        project.LastUpdatedUtc,
        project.EndDate ?? DateOnly.MaxValue,
        project.Id);
}
