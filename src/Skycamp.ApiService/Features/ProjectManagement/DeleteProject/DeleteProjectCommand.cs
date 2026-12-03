using FluentValidation;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Http;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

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

public sealed class DeleteProjectCommandHandler(ApplicationDbContext dbContext, AccessGuard access, TimeProvider timeProvider) : ICommandHandler<DeleteProjectCommand>
{
    public async Task ExecuteAsync(DeleteProjectCommand command, CancellationToken ct = default)
    {
        var (project, _, user) = await access.RequireProjectAsync(command.WorkspaceId, command.ProjectId, Permission.DeleteProject, ct);

        command.ExpectedVersion.Require(project.RowVersion);

        await dbContext.DeleteProjectsAsync([project], user.Id, user.DisplayName, timeProvider.GetUtcNow().UtcDateTime, ct);
    }
}
