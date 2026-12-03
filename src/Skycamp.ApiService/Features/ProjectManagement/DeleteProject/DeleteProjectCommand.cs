using FluentValidation;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Http;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Features.ProjectManagement.DeleteProject;

public sealed record DeleteProjectCommand : ICommand
{
    public required VersionPrecondition ExpectedVersion { get; init; }
    public required Guid ProjectId { get; set; }
    public required Guid WorkspaceId { get; set; }
}

public sealed class DeleteProjectCommandValidator : AbstractValidator<DeleteProjectCommand>
{
    public DeleteProjectCommandValidator()
    {
        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.WorkspaceId)
            .NotEmpty();
    }
}

public sealed class DeleteProjectCommandHandler(ApplicationDbContext dbContext, AccessGuard access) : ICommandHandler<DeleteProjectCommand>
{
    public async Task ExecuteAsync(DeleteProjectCommand command, CancellationToken ct = default)
    {
        var (project, _, _) = await access.RequireProjectAsync(command.WorkspaceId, command.ProjectId, Permission.DeleteProject, ct);

        command.ExpectedVersion.Require(project.RowVersion);

        dbContext.Todos.RemoveRange(dbContext.Todos.Where(t => t.ProjectId == project.Id));
        dbContext.BoardColumns.RemoveRange(dbContext.BoardColumns.Where(c => c.ProjectId == project.Id));
        dbContext.ProjectActivities.RemoveRange(dbContext.ProjectActivities.Where(pa => pa.ProjectId == project.Id));
        dbContext.ProjectUsers.RemoveRange(dbContext.ProjectUsers.Where(pu => pu.ProjectId == project.Id));
        dbContext.Projects.Remove(project);

        await dbContext.SaveChangesAsync(ct);
    }
}
