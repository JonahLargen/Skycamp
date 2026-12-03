using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.RemoveProjectUser;

public sealed record RemoveProjectUserCommand : ICommand
{
    public required Guid WorkspaceId { get; init; }
    public required Guid ProjectId { get; init; }
    public required string UserId { get; init; }
    public required string CurrentUserName { get; init; }
}

public sealed class RemoveProjectUserCommandValidator : AbstractValidator<RemoveProjectUserCommand>
{
    public RemoveProjectUserCommandValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.UserId)
            .NotEmpty();

        RuleFor(x => x.CurrentUserName)
            .NotEmpty();
    }
}

public sealed class RemoveProjectUserCommandHandler(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager) : FastEndpoints.CommandHandler<RemoveProjectUserCommand>, ICommandHandler<RemoveProjectUserCommand>
{
    public override async Task ExecuteAsync(RemoveProjectUserCommand command, CancellationToken ct = default)
    {
        var currentUser = await userManager.FindByNameAsync(command.CurrentUserName);

        if (currentUser == null)
        {
            ThrowError("Current user does not exist", statusCode: 500);
        }

        var projectExists = await dbContext.Projects
            .AnyAsync(p => p.Id == command.ProjectId && p.WorkspaceId == command.WorkspaceId, ct);

        if (!projectExists)
        {
            ThrowError("Project does not exist", statusCode: 404);
        }

        await dbContext.LockProjectMembersAsync(command.ProjectId, ct);

        // Check if current user has permission (Owner or Admin on the project)
        var currentUserProject = await dbContext.ProjectUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(pu => pu.ProjectId == command.ProjectId && pu.UserId == currentUser.Id, ct);

        if (currentUserProject is not { RoleName: "Owner" or "Admin" })
        {
            ThrowError("You do not have permission to remove users from this project", statusCode: 403);
        }

        // Get the user to remove
        var projectUser = await dbContext.ProjectUsers
            .FirstOrDefaultAsync(pu => pu.ProjectId == command.ProjectId && pu.UserId == command.UserId, ct);

        if (projectUser == null)
        {
            ThrowError("User is not a member of this project", statusCode: 404);
        }

        // Admins cannot remove Owners
        if (currentUserProject.RoleName == "Admin" && projectUser.RoleName == "Owner")
        {
            ThrowError("Admins cannot remove project Owners", statusCode: 403);
        }

        // The last Owner has to stay
        if (projectUser.RoleName == "Owner")
        {
            var hasOtherOwner = await dbContext.ProjectUsers
                .AnyAsync(u => u.ProjectId == command.ProjectId && u.UserId != projectUser.UserId && u.RoleName == "Owner", ct);

            if (!hasOtherOwner)
            {
                ThrowError("A project must have at least one Owner", statusCode: 409);
            }
        }

        // Remove user from project
        dbContext.ProjectUsers.Remove(projectUser);

        await dbContext.SaveChangesAsync(ct);
    }
}
