using FluentValidation;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Features.ProjectManagement.UpdateProjectProgress;

public sealed record UpdateProjectProgressCommand : ICommand
{
    public required VersionPrecondition ExpectedVersion { get; init; }
    public required Guid ProjectId { get; set; }
    public required Guid WorkspaceId { get; set; }
    public required decimal Progress { get; set; }
}

public sealed class UpdateProjectProgressCommandValidator : AbstractValidator<UpdateProjectProgressCommand>
{
    public UpdateProjectProgressCommandValidator()
    {
        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.Progress)
           .NotNull()
           .InclusiveBetween(0, 1);
    }
}

public sealed class UpdateProjectProgressCommandHandler(ApplicationDbContext dbContext, AccessGuard access, TimeProvider timeProvider) : ICommandHandler<UpdateProjectProgressCommand>
{
    public async Task ExecuteAsync(UpdateProjectProgressCommand command, CancellationToken ct = default)
    {
        var (project, _, _) = await access.RequireProjectAsync(command.WorkspaceId, command.ProjectId, Permission.EditProject, ct);

        if (project.ArchivedUtc != null)
        {
            throw new DomainException(ProjectErrors.Archived);
        }

        command.ExpectedVersion.Require(project.RowVersion);

        project.Progress = command.Progress;
        project.LastUpdatedUtc = timeProvider.GetUtcNow().UtcDateTime;

        await dbContext.SaveChangesAsync(ct);
    }
}
