using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;

namespace Skycamp.ApiService.Features.ProjectManagement.ArchiveProject;

public sealed record ArchiveProjectCommand : ICommand<ArchiveProjectResult>
{
    public required Guid ProjectId { get; set; }
    public required Guid WorkspaceId { get; set; }
    public required string ArchiveUserName { get; set; }
}

public sealed class ArchiveProjectCommandValidator : AbstractValidator<ArchiveProjectCommand>
{
    public ArchiveProjectCommandValidator()
    {
        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.ArchiveUserName)
            .NotEmpty();
    }
}

public sealed class ArchiveProjectResult
{
    public required bool IsArchived { get; set; }
}

public sealed class ArchiveProjectCommandHandler(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager, TimeProvider timeProvider) : FastEndpoints.CommandHandler<ArchiveProjectCommand, ArchiveProjectResult>, ICommandHandler<ArchiveProjectCommand, ArchiveProjectResult>
{
    public override async Task<ArchiveProjectResult> ExecuteAsync(ArchiveProjectCommand command, CancellationToken ct = default)
    {
        var user = await userManager.FindByNameAsync(command.ArchiveUserName);

        if (user == null)
        {
            ThrowError("User does not exist", statusCode: 500);
        }

        var project = await dbContext.Projects
            .FirstOrDefaultAsync(p => p.Id == command.ProjectId && p.WorkspaceId == command.WorkspaceId, ct);

        if (project == null)
        {
            ThrowError("Project does not exist", statusCode: 404);
        }

        var projectUser = await dbContext.ProjectUsers
            .FirstOrDefaultAsync(pu => pu.ProjectId == project.Id && pu.UserId == user.Id, ct);

        if (projectUser is not { RoleName: "Owner" or "Admin" })
        {
            ThrowError("You do not have access to archive this project", statusCode: 403);
        }

        if (project.ArchivedUtc != null)
        {
            ThrowError("Project is already archived", statusCode: 400);
        }

        project.ArchivedUtc = timeProvider.GetUtcNow().UtcDateTime;
        project.LastUpdatedUtc = timeProvider.GetUtcNow().UtcDateTime;

        dbContext.Projects.Update(project);

        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            ThrowError("Project was updated by another process. Please retry.", statusCode: 409);
        }

        return new ArchiveProjectResult
        {
            IsArchived = true
        };
    }
}
