using FluentValidation;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Features.ProjectManagement.UnarchiveProject;

public sealed record UnarchiveProjectCommand : ICommand<UnarchiveProjectResult>
{
    public required Guid ProjectId { get; set; }
    public required Guid WorkspaceId { get; set; }
}

public sealed class UnarchiveProjectCommandValidator : AbstractValidator<UnarchiveProjectCommand>
{
    public UnarchiveProjectCommandValidator()
    {
        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.WorkspaceId)
            .NotEmpty();
    }
}

public sealed class UnarchiveProjectResult
{
    public required bool IsArchived { get; set; }
}

public sealed class UnarchiveProjectCommandHandler(ApplicationDbContext dbContext, AccessGuard access, TimeProvider timeProvider) : ICommandHandler<UnarchiveProjectCommand, UnarchiveProjectResult>
{
    public async Task<UnarchiveProjectResult> ExecuteAsync(UnarchiveProjectCommand command, CancellationToken ct = default)
    {
        var (project, _, _) = await access.RequireProjectAsync(command.WorkspaceId, command.ProjectId, Permission.EditProject, ct);

        if (project.ArchivedUtc == null)
        {
            throw new DomainException(ProjectErrors.NotArchived);
        }

        project.ArchivedUtc = null;
        project.LastUpdatedUtc = timeProvider.GetUtcNow().UtcDateTime;

        await dbContext.SaveChangesAsync(ct);

        return new UnarchiveProjectResult
        {
            IsArchived = false
        };
    }
}
