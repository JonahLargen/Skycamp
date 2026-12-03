using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.RemoveWorkspaceUser;

public sealed record RemoveWorkspaceUserCommand : ICommand
{
    public required Guid WorkspaceId { get; init; }
    public required string UserId { get; init; }
    public required string CurrentUserName { get; init; }
}

public sealed class RemoveWorkspaceUserCommandValidator : AbstractValidator<RemoveWorkspaceUserCommand>
{
    public RemoveWorkspaceUserCommandValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.UserId)
            .NotEmpty();

        RuleFor(x => x.CurrentUserName)
            .NotEmpty();
    }
}

public sealed class RemoveWorkspaceUserCommandHandler(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager) : FastEndpoints.CommandHandler<RemoveWorkspaceUserCommand>, ICommandHandler<RemoveWorkspaceUserCommand>
{
    public override async Task ExecuteAsync(RemoveWorkspaceUserCommand command, CancellationToken ct = default)
    {
        var currentUser = await userManager.FindByNameAsync(command.CurrentUserName);

        if (currentUser == null)
        {
            ThrowError("Current user does not exist", statusCode: 500);
        }

        await dbContext.LockWorkspaceMembersAsync(command.WorkspaceId, ct);

        // Check if current user has permission (Owner or Admin)
        var currentUserWorkspace = await dbContext.WorkspaceUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(wu => wu.WorkspaceId == command.WorkspaceId && wu.UserId == currentUser.Id, ct);

        if (currentUserWorkspace is not { RoleName: "Owner" or "Admin" })
        {
            ThrowError("You do not have permission to remove users from this workspace", statusCode: 403);
        }

        // Get the user to remove
        var workspaceUser = await dbContext.WorkspaceUsers
            .FirstOrDefaultAsync(wu => wu.WorkspaceId == command.WorkspaceId && wu.UserId == command.UserId, ct);

        if (workspaceUser == null)
        {
            ThrowError("User is not a member of this workspace", statusCode: 404);
        }

        // Admins cannot remove Owners
        if (currentUserWorkspace.RoleName == "Admin" && workspaceUser.RoleName == "Owner")
        {
            ThrowError("Admins cannot remove workspace Owners", statusCode: 403);
        }

        // The last Owner has to stay
        if (workspaceUser.RoleName == "Owner")
        {
            var hasOtherOwner = await dbContext.WorkspaceUsers
                .AnyAsync(u => u.WorkspaceId == command.WorkspaceId && u.UserId != workspaceUser.UserId && u.RoleName == "Owner", ct);

            if (!hasOtherOwner)
            {
                ThrowError("A workspace must have at least one Owner", statusCode: 409);
            }
        }

        // Remove user from all projects in this workspace
        var projectUsers = await dbContext.ProjectUsers
            .Where(pu => pu.Project.WorkspaceId == command.WorkspaceId && pu.UserId == command.UserId)
            .ToListAsync(ct);

        dbContext.ProjectUsers.RemoveRange(projectUsers);

        // Remove user from workspace
        dbContext.WorkspaceUsers.Remove(workspaceUser);

        await dbContext.SaveChangesAsync(ct);
    }
}
