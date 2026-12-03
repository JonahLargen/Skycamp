using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.JoinAllAccessProject;

public sealed record JoinAllAccessProjectCommand : ICommand
{
    public required Guid WorkspaceId { get; init; }
    public required Guid ProjectId { get; init; }
    public required string UserName { get; init; }
}

public sealed class JoinAllAccessProjectCommandValidator : AbstractValidator<JoinAllAccessProjectCommand>
{
    public JoinAllAccessProjectCommandValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.UserName)
            .NotEmpty();
    }
}

public sealed class JoinAllAccessProjectCommandHandler(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager, TimeProvider timeProvider) : FastEndpoints.CommandHandler<JoinAllAccessProjectCommand>, ICommandHandler<JoinAllAccessProjectCommand>
{
    public override async Task ExecuteAsync(JoinAllAccessProjectCommand command, CancellationToken ct = default)
    {
        var user = await userManager.FindByNameAsync(command.UserName);

        if (user == null)
        {
            ThrowError("User does not exist", statusCode: 500);
        }

        // Check if user is in the workspace
        var workspaceUser = await dbContext.WorkspaceUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(wu => wu.WorkspaceId == command.WorkspaceId && wu.UserId == user.Id, ct);

        if (workspaceUser == null)
        {
            ThrowError("You must be a member of the workspace to join this project", statusCode: 403);
        }

        // Verify project exists and is all-access
        var project = await dbContext.Projects
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == command.ProjectId && p.WorkspaceId == command.WorkspaceId, ct);

        if (project == null)
        {
            ThrowError("Project does not exist", statusCode: 404);
        }

        if (!project.IsAllAccess)
        {
            ThrowError("This project is not marked as all-access", statusCode: 400);
        }

        // Check if user is already in the project
        var existingProjectUser = await dbContext.ProjectUsers
            .FirstOrDefaultAsync(pu => pu.ProjectId == command.ProjectId && pu.UserId == user.Id, ct);

        if (existingProjectUser != null)
        {
            ThrowError("You are already a member of this project", statusCode: 400);
        }

        // Add user as Viewer to the project (all-access projects start as Viewer)
        var projectUser = new ProjectUser
        {
            ProjectId = command.ProjectId,
            UserId = user.Id,
            RoleName = "Viewer",
            JoinedUtc = timeProvider.GetUtcNow().UtcDateTime
        };

        dbContext.ProjectUsers.Add(projectUser);
        await dbContext.SaveChangesAsync(ct);
    }
}
