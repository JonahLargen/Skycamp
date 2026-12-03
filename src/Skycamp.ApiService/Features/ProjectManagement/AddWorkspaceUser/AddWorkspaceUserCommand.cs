using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.AddWorkspaceUser;

public sealed record AddWorkspaceUserCommand : ICommand
{
    public required Guid WorkspaceId { get; init; }
    public required string UserId { get; init; }
    public required string RoleName { get; init; }
    public required string CurrentUserName { get; init; }
}

public sealed class AddWorkspaceUserCommandValidator : AbstractValidator<AddWorkspaceUserCommand>
{
    public AddWorkspaceUserCommandValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.UserId)
            .NotEmpty();

        RuleFor(x => x.RoleName)
            .NotEmpty()
            .Must(role => new[] { "Owner", "Admin", "Member", "Viewer" }.Contains(role))
            .WithMessage("RoleName must be Owner, Admin, Member, or Viewer");

        RuleFor(x => x.CurrentUserName)
            .NotEmpty();
    }
}

public sealed class AddWorkspaceUserCommandHandler(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager, TimeProvider timeProvider) : FastEndpoints.CommandHandler<AddWorkspaceUserCommand>, ICommandHandler<AddWorkspaceUserCommand>
{
    public override async Task ExecuteAsync(AddWorkspaceUserCommand command, CancellationToken ct = default)
    {
        var currentUser = await userManager.FindByNameAsync(command.CurrentUserName);

        if (currentUser == null)
        {
            ThrowError("Current user does not exist", statusCode: 500);
        }

        // Check if current user has permission (Owner or Admin)
        var currentUserWorkspace = await dbContext.WorkspaceUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(wu => wu.WorkspaceId == command.WorkspaceId && wu.UserId == currentUser.Id, ct);

        if (currentUserWorkspace is not { RoleName: "Owner" or "Admin" })
        {
            ThrowError("You do not have permission to add users to this workspace", statusCode: 403);
        }

        // Admins cannot add Owners
        if (currentUserWorkspace.RoleName == "Admin" && command.RoleName == "Owner")
        {
            ThrowError("Admins cannot add workspace Owners", statusCode: 403);
        }

        // Verify the user to add exists
        var userToAdd = await userManager.FindByIdAsync(command.UserId);

        if (userToAdd == null)
        {
            ThrowError("User to add does not exist", statusCode: 404);
        }

        // Check if user is already in the workspace
        var existingWorkspaceUser = await dbContext.WorkspaceUsers
            .FirstOrDefaultAsync(wu => wu.WorkspaceId == command.WorkspaceId && wu.UserId == command.UserId, ct);

        if (existingWorkspaceUser != null)
        {
            ThrowError("User is already a member of this workspace", statusCode: 400);
        }

        // Validate role
        var validRoles = new[] { "Owner", "Admin", "Member", "Viewer" };
        if (!validRoles.Contains(command.RoleName))
        {
            ThrowError("Invalid role name", statusCode: 400);
        }

        // Create new workspace user
        var workspaceUser = new WorkspaceUser
        {
            WorkspaceId = command.WorkspaceId,
            UserId = command.UserId,
            RoleName = command.RoleName,
            JoinedUtc = timeProvider.GetUtcNow().UtcDateTime
        };

        dbContext.WorkspaceUsers.Add(workspaceUser);
        await dbContext.SaveChangesAsync(ct);
    }
}
