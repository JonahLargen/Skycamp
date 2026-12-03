using FluentValidation;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Http;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Features.ProjectManagement.UpdateWorkspace;

public sealed record UpdateWorkspaceCommand : ICommand
{
    public required VersionPrecondition ExpectedVersion { get; init; }
    public required Guid Id { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
}

public sealed class UpdateWorkspaceCommandValidator : AbstractValidator<UpdateWorkspaceCommand>
{
    public UpdateWorkspaceCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty();

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.Description)
            .MaximumLength(500)
            .When(x => !string.IsNullOrEmpty(x.Description));
    }
}

public sealed class UpdateWorkspaceCommandHandler(ApplicationDbContext dbContext, AccessGuard access, TimeProvider timeProvider) : ICommandHandler<UpdateWorkspaceCommand>
{
    public async Task ExecuteAsync(UpdateWorkspaceCommand command, CancellationToken ct = default)
    {
        var (workspace, _, _) = await access.RequireWorkspaceAsync(command.Id, Permission.EditWorkspace, ct);

        command.ExpectedVersion.Require(workspace.RowVersion);

        workspace.Name = command.Name.Trim();
        workspace.Description = command.Description?.Trim();
        workspace.LastUpdatedUtc = timeProvider.GetUtcNow().UtcDateTime;

        await dbContext.SaveChangesAsync(ct);
    }
}
