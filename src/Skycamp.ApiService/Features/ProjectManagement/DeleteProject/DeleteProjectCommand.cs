using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;

namespace Skycamp.ApiService.Features.ProjectManagement.DeleteProject;

public sealed record DeleteProjectCommand : ICommand
{
    public required Guid ProjectId { get; set; }
    public required Guid WorkspaceId { get; set; }
    public required string DeleteUserName { get; set; }
}

public sealed class DeleteProjectCommandValidator : AbstractValidator<DeleteProjectCommand>
{
    public DeleteProjectCommandValidator()
    {
        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.DeleteUserName)
            .NotEmpty();
    }
}

public sealed class DeleteProjectCommandHandler(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager) : FastEndpoints.CommandHandler<DeleteProjectCommand>, ICommandHandler<DeleteProjectCommand>
{
    public override async Task ExecuteAsync(DeleteProjectCommand command, CancellationToken ct = default)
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

        var workspaceUser = await dbContext.ProjectUsers
            .FirstOrDefaultAsync(wu => wu.ProjectId == project.Id && wu.UserId == user.Id, ct);

        if (workspaceUser is not { RoleName: "Owner" or "Admin" })
        {
            ThrowError("You do not have access to delete this project", statusCode: 403);
        }

        var todos = dbContext.Todos.Where(t => t.ProjectId == project.Id);

        dbContext.Todos.RemoveRange(todos);

        var projectActivities = dbContext.ProjectActivities.Where(pa => pa.ProjectId == project.Id);

        dbContext.ProjectActivities.RemoveRange(projectActivities);

        var projectUsers = dbContext.ProjectUsers.Where(pu => pu.ProjectId == project.Id);

        dbContext.ProjectUsers.RemoveRange(projectUsers);

        dbContext.Projects.Remove(project);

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
