using FluentValidation;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Features.ProjectManagement.UpdateProjectDates;

public sealed record UpdateProjectDatesCommand : ICommand
{
    public required VersionPrecondition ExpectedVersion { get; init; }
    public required Guid ProjectId { get; set; }
    public required Guid WorkspaceId { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
}

public sealed class UpdateProjectDatesCommandValidator : AbstractValidator<UpdateProjectDatesCommand>
{
    public UpdateProjectDatesCommandValidator()
    {
        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.StartDate)
            .NotNull();

        RuleFor(x => x.EndDate)
            .NotNull();

        RuleFor(x => x.EndDate)
            .GreaterThanOrEqualTo(x => x.StartDate)
            .WithMessage("EndDate must be greater than or equal to StartDate.");
    }
}

public sealed class UpdateProjectDatesCommandHandler(ApplicationDbContext dbContext, AccessGuard access, TimeProvider timeProvider) : ICommandHandler<UpdateProjectDatesCommand>
{
    public async Task ExecuteAsync(UpdateProjectDatesCommand command, CancellationToken ct = default)
    {
        var (project, _, _) = await access.RequireProjectAsync(command.WorkspaceId, command.ProjectId, Permission.EditProject, ct);

        if (project.ArchivedUtc != null)
        {
            throw new DomainException(ProjectErrors.Archived);
        }

        command.ExpectedVersion.Require(project.RowVersion);

        project.StartDate = command.StartDate;
        project.EndDate = command.EndDate;
        project.LastUpdatedUtc = timeProvider.GetUtcNow().UtcDateTime;

        await dbContext.SaveChangesAsync(ct);
    }
}
