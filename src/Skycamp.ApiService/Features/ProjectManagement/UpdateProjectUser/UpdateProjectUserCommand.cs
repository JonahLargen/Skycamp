using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.UpdateProjectUser;

public sealed record UpdateProjectUserCommand : ICommand
{
    public required Guid WorkspaceId { get; init; }
    public required Guid ProjectId { get; init; }
    public required string UserId { get; init; }
    public required string RoleName { get; init; }
    public required string CurrentUserName { get; init; }
}

public sealed class UpdateProjectUserCommandValidator : AbstractValidator<UpdateProjectUserCommand>
{
    public UpdateProjectUserCommandValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.ProjectId)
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

public sealed class UpdateProjectUserCommandHandler(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager) : FastEndpoints.CommandHandler<UpdateProjectUserCommand>, ICommandHandler<UpdateProjectUserCommand>
{
    public override async Task ExecuteAsync(UpdateProjectUserCommand command, CancellationToken ct = default)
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
            ThrowError("You do not have permission to update users in this project", statusCode: 403);
        }

        // Get the user to update
        var projectUser = await dbContext.ProjectUsers
            .FirstOrDefaultAsync(pu => pu.ProjectId == command.ProjectId && pu.UserId == command.UserId, ct);

        if (projectUser == null)
        {
            ThrowError("User is not a member of this project", statusCode: 404);
        }

        // Admins cannot change Owner roles
        if (currentUserProject.RoleName == "Admin" && projectUser.RoleName == "Owner")
        {
            ThrowError("Admins cannot modify project Owners", statusCode: 403);
        }

        // Admins cannot promote users to Owner
        if (currentUserProject.RoleName == "Admin" && command.RoleName == "Owner")
        {
            ThrowError("Admins cannot promote users to Owner", statusCode: 403);
        }

        // Validate role
        var validRoles = new[] { "Owner", "Admin", "Member", "Viewer" };
        if (!validRoles.Contains(command.RoleName))
        {
            ThrowError("Invalid role name", statusCode: 400);
        }

        // The last Owner has to stay
        if (projectUser.RoleName == "Owner" && command.RoleName != "Owner")
        {
            var hasOtherOwner = await dbContext.ProjectUsers
                .AnyAsync(u => u.ProjectId == command.ProjectId && u.UserId != projectUser.UserId && u.RoleName == "Owner", ct);

            if (!hasOtherOwner)
            {
                ThrowError("A project must have at least one Owner", statusCode: 409);
            }
        }

        projectUser.RoleName = command.RoleName;

        await dbContext.SaveChangesAsync(ct);
    }
}
