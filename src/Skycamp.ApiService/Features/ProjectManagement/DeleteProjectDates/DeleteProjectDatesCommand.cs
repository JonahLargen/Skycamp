using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;

namespace Skycamp.ApiService.Features.ProjectManagement.DeleteProjectDates;

public sealed record DeleteProjectDatesCommand : ICommand
{
    public required Guid ProjectId { get; set; }
    public required Guid WorkspaceId { get; set; }
    public required string DeleteUserName { get; set; }
}

public sealed class DeleteProjectDatesCommandValidator : AbstractValidator<DeleteProjectDatesCommand>
{
    public DeleteProjectDatesCommandValidator()
    {
        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.WorkspaceId)
            .NotEmpty();
    }
}

public sealed class DeleteProjectDatesCommandHandler(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager, TimeProvider timeProvider) : FastEndpoints.CommandHandler<DeleteProjectDatesCommand>, ICommandHandler<DeleteProjectDatesCommand>
{
    public override async Task ExecuteAsync(DeleteProjectDatesCommand command, CancellationToken ct = default)
    {
        var user = await userManager.FindByNameAsync(command.DeleteUserName);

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
            ThrowError("You do not have access to update this project", statusCode: 403);
        }

        if (project.ArchivedUtc != null)
        {
            ThrowError("Project is archived", statusCode: 400);
        }

        project.StartDate = null;
        project.EndDate = null;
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
    }
}
