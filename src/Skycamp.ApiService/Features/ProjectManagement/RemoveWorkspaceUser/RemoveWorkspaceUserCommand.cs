using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.RemoveWorkspaceUser;

public sealed record RemoveWorkspaceUserCommand : ICommand
{
    public required Guid WorkspaceId { get; init; }
    public required string UserId { get; init; }
}

public sealed class RemoveWorkspaceUserCommandValidator : AbstractValidator<RemoveWorkspaceUserCommand>
{
    public RemoveWorkspaceUserCommandValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.UserId)
            .NotEmpty();
    }
}

public sealed class RemoveWorkspaceUserCommandHandler(ApplicationDbContext dbContext, AccessGuard access) : ICommandHandler<RemoveWorkspaceUserCommand>
{
    public async Task ExecuteAsync(RemoveWorkspaceUserCommand command, CancellationToken ct = default)
    {
        await dbContext.LockWorkspaceMembersAsync(command.WorkspaceId, ct);

        var (workspace, role, _) = await access.RequireWorkspaceAsync(command.WorkspaceId, Permission.ManageWorkspaceMembers, ct);

        var workspaceUser = await dbContext.WorkspaceUsers
            .FirstOrDefaultAsync(wu => wu.WorkspaceId == workspace.Id && wu.UserId == command.UserId, ct)
            ?? throw new DomainException(WorkspaceErrors.MemberNotFound);

        if (!PermissionPolicy.CanManage(role, workspaceUser.RoleName))
        {
            throw new DomainException(WorkspaceErrors.OwnerProtected);
        }

        if (workspaceUser.RoleName == Role.Owner
            && !await dbContext.WorkspaceUsers.AnyAsync(u => u.WorkspaceId == workspace.Id && u.UserId != workspaceUser.UserId && u.RoleName == Role.Owner, ct))
        {
            throw new DomainException(WorkspaceErrors.LastOwner);
        }

        await dbContext.LockMembersOfAllProjectsAsync(workspace.Id, ct);

        var isSoleProjectOwner = await dbContext.ProjectUsers.AnyAsync(
            pu => pu.Project.WorkspaceId == workspace.Id
                && pu.UserId == command.UserId
                && pu.RoleName == Role.Owner
                && !pu.Project.Users.Any(u => u.UserId != command.UserId && u.RoleName == Role.Owner),
            ct);

        if (isSoleProjectOwner)
        {
            throw new DomainException(WorkspaceErrors.SoleProjectOwner);
        }

        var projectUsers = await dbContext.ProjectUsers
            .Where(pu => pu.Project.WorkspaceId == workspace.Id && pu.UserId == command.UserId)
            .ToListAsync(ct);

        dbContext.ProjectUsers.RemoveRange(projectUsers);
        dbContext.WorkspaceUsers.Remove(workspaceUser);

        await dbContext.SaveChangesAsync(ct);
    }
}
