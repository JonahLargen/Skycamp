using FluentValidation;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Features.ProjectManagement.ArchiveProject;

public sealed record ArchiveProjectCommand : ICommand<ArchiveProjectResult>
{
    public required Guid ProjectId { get; set; }
    public required Guid WorkspaceId { get; set; }
}

public sealed class ArchiveProjectCommandValidator : AbstractValidator<ArchiveProjectCommand>
{
    public ArchiveProjectCommandValidator()
    {
        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.WorkspaceId)
            .NotEmpty();
    }
}

public sealed class ArchiveProjectResult
{
    public required bool IsArchived { get; set; }
}

public sealed class ArchiveProjectCommandHandler(ApplicationDbContext dbContext, AccessGuard access, TimeProvider timeProvider) : ICommandHandler<ArchiveProjectCommand, ArchiveProjectResult>
{
    public async Task<ArchiveProjectResult> ExecuteAsync(ArchiveProjectCommand command, CancellationToken ct = default)
    {
        var (project, _, _) = await access.RequireProjectAsync(command.WorkspaceId, command.ProjectId, Permission.EditProject, ct);

        if (project.ArchivedUtc != null)
        {
            throw new DomainException(ProjectErrors.Archived);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        project.ArchivedUtc = now;
        project.LastUpdatedUtc = now;

        await dbContext.SaveChangesAsync(ct);

        return new ArchiveProjectResult
        {
            IsArchived = true
        };
    }
}
