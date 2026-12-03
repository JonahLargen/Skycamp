using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;

namespace Skycamp.ApiService.Features.ProjectManagement.DeleteWorkspace;

public sealed record DeleteWorkspaceCommand : ICommand
{
    public required Guid Id { get; set; }
    public required string DeleteUserName { get; set; }
}

public sealed class DeleteWorkspaceCommandValidator : AbstractValidator<DeleteWorkspaceCommand>
{
    public DeleteWorkspaceCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty();

        RuleFor(x => x.DeleteUserName)
            .NotEmpty();
    }
}

public sealed class DeleteWorkspaceCommandHandler(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager) : FastEndpoints.CommandHandler<DeleteWorkspaceCommand>, ICommandHandler<DeleteWorkspaceCommand>
{
    public override async Task ExecuteAsync(DeleteWorkspaceCommand command, CancellationToken ct = default)
    {
        var editUser = await userManager.FindByNameAsync(command.DeleteUserName);

        if (editUser == null)
        {
            ThrowError("User does not exist", statusCode: 500);
        }

        var workspace = await dbContext.Workspaces.FirstOrDefaultAsync(w => w.Id == command.Id, ct);

        if (workspace == null)
        {
            ThrowError("Workspace does not exist", statusCode: 404);
        }

        var workspaceUser = await dbContext.WorkspaceUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(wu => wu.WorkspaceId == command.Id && wu.UserId == editUser.Id, ct);

        if (workspaceUser is not { RoleName: "Owner" or "Admin" })
        {
            ThrowError("You do not have access to delete this workspace", statusCode: 403);
        }

        var projects = dbContext.Projects.Where(p => p.WorkspaceId == workspace.Id);
        var projectIds = projects.Select(p => p.Id);

        dbContext.Todos.RemoveRange(dbContext.Todos.Where(t => projectIds.Contains(t.ProjectId)));
        dbContext.ProjectActivities.RemoveRange(dbContext.ProjectActivities.Where(pa => projectIds.Contains(pa.ProjectId)));
        dbContext.ProjectUsers.RemoveRange(dbContext.ProjectUsers.Where(pu => projectIds.Contains(pu.ProjectId)));
        dbContext.Projects.RemoveRange(projects);
        dbContext.WorkspaceUsers.RemoveRange(dbContext.WorkspaceUsers.Where(wu => wu.WorkspaceId == workspace.Id));
        dbContext.Workspaces.Remove(workspace);

        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            ThrowError("Workspace was updated by another process. Please retry.", statusCode: 409);
        }
    }
}
