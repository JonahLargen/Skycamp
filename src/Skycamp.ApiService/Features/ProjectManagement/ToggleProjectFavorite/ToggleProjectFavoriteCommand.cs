using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Features.ProjectManagement.ToggleProjectFavorite;

public sealed record ToggleProjectFavoriteCommand : ICommand<ToggleProjectFavoriteResult>
{
    public required Guid ProjectId { get; set; }
    public required Guid WorkspaceId { get; set; }
}

public sealed class ToggleProjectFavoriteCommandValidator : AbstractValidator<ToggleProjectFavoriteCommand>
{
    public ToggleProjectFavoriteCommandValidator()
    {
        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.WorkspaceId)
            .NotEmpty();
    }
}

public sealed class ToggleProjectFavoriteResult
{
    public required bool IsFavorite { get; set; }
}

public sealed class ToggleProjectFavoriteCommandHandler(ApplicationDbContext dbContext, AccessGuard access) : ICommandHandler<ToggleProjectFavoriteCommand, ToggleProjectFavoriteResult>
{
    public async Task<ToggleProjectFavoriteResult> ExecuteAsync(ToggleProjectFavoriteCommand command, CancellationToken ct = default)
    {
        var (project, _, user) = await access.RequireProjectAsync(command.WorkspaceId, command.ProjectId, Permission.ViewProject, ct);

        var projectUser = await dbContext.ProjectUsers.FirstAsync(pu => pu.ProjectId == project.Id && pu.UserId == user.Id, ct);

        projectUser.IsFavorite = !projectUser.IsFavorite;

        await dbContext.SaveChangesAsync(ct);

        return new ToggleProjectFavoriteResult
        {
            IsFavorite = projectUser.IsFavorite
        };
    }
}
