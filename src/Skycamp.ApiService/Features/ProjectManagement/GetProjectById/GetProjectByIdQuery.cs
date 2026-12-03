using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.GetProjectById;

public sealed record GetProjectByIdQuery : IQuery<GetProjectByIdResult>
{
    public required Guid WorkspaceId { get; init; }
    public required Guid ProjectId { get; init; }
}

public sealed class GetProjectByIdQueryValidator : AbstractValidator<GetProjectByIdQuery>
{
    public GetProjectByIdQueryValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.ProjectId)
           .NotEmpty();
    }
}

public sealed record GetProjectByIdResult
{
    public required Guid Id { get; init; }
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
    public List<GetProjectByIdResultUser> Users { get; set; } = new();
}

public sealed record GetProjectByIdResultUser
{
    public required string Id { get; init; }
    public string? UserName { get; init; }
    public string? DisplayName { get; init; }
    public required Role RoleName { get; init; }
    public string? AvatarUrl { get; init; }
}

public sealed class GetProjectByIdQueryHandler(ApplicationDbContext dbContext, AccessGuard access) : IQueryHandler<GetProjectByIdQuery, GetProjectByIdResult>
{
    public async Task<GetProjectByIdResult> ExecuteAsync(GetProjectByIdQuery query, CancellationToken ct = default)
    {
        var (project, role, _) = await access.RequireProjectAsync(query.WorkspaceId, query.ProjectId, Permission.ViewProject, ct);

        var createUserDisplayName = await dbContext.Users
            .Where(u => u.Id == project.CreateUserId)
            .Select(u => u.DisplayName)
            .FirstOrDefaultAsync(ct);

        var users = await dbContext.ProjectUsers
            .Where(pu => pu.ProjectId == project.Id)
            .Select(pu => new GetProjectByIdResultUser
            {
                Id = pu.User.Id,
                UserName = pu.User.UserName,
                DisplayName = pu.User.DisplayName,
                RoleName = pu.RoleName,
                AvatarUrl = pu.User.AvatarUrl
            })
            .ToListAsync(ct);

        return new GetProjectByIdResult
        {
            Id = project.Id,
            Name = project.Name,
            Description = project.Description,
            RoleName = role,
            IsAllAccess = project.IsAllAccess,
            CreateUserId = project.CreateUserId,
            CreateUserDisplayName = createUserDisplayName,
            CreatedUtc = project.CreatedUtc,
            LastUpdatedUtc = project.LastUpdatedUtc,
            Progress = project.Progress,
            ArchivedUtc = project.ArchivedUtc,
            StartDate = project.StartDate,
            EndDate = project.EndDate,
            Users = users
        };
    }
}
