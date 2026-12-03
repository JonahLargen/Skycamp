using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;

namespace Skycamp.ApiService.Features.ProjectManagement.GetProjectsByWorkspaceId;

public sealed record GetProjectsByWorkspaceIdQuery : IQuery<GetProjectsByWorkspaceIdResult>
{
    public required Guid WorkspaceId { get; init; }
    public required string UserName { get; init; }
}

public sealed class GetProjectsByWorkspaceIdQueryValidator : AbstractValidator<GetProjectsByWorkspaceIdQuery>
{
    public GetProjectsByWorkspaceIdQueryValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.UserName)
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
    public required string Name { get; init; }
    public string? Description { get; init; }
    public required string RoleName { get; init; }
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
    public required string RoleName { get; init; }
    public string? AvatarUrl { get; init; }
}

public sealed class GetProjectsByWorkspaceIdQueryHandler(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager) : FastEndpoints.CommandHandler<GetProjectsByWorkspaceIdQuery, GetProjectsByWorkspaceIdResult>, IQueryHandler<GetProjectsByWorkspaceIdQuery, GetProjectsByWorkspaceIdResult>
{
    public override async Task<GetProjectsByWorkspaceIdResult> ExecuteAsync(GetProjectsByWorkspaceIdQuery query, CancellationToken ct = default)
    {
        var user = await userManager.FindByNameAsync(query.UserName);

        if (user == null)
        {
            ThrowError("User does not exist", statusCode: 500);
        }

        var projects = await dbContext.ProjectUsers
            .Include(p => p.Project)
            .ThenInclude(p => p.CreateUser)
            .Where(pu => pu.UserId == user.Id && pu.Project.WorkspaceId == query.WorkspaceId)
            .OrderBy(pu => pu.Project.ArchivedUtc.HasValue)
            .ThenByDescending(pu => pu.IsFavorite)
            .ThenBy(pu => pu.Project.Name)
            .Select(pu => new GetProjectsByWorkspaceIdResultItem
            {
                Id = pu.Project.Id,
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
            .ToListAsync(cancellationToken: ct);

        return new GetProjectsByWorkspaceIdResult
        {
            Projects = projects
        };
    }
}
