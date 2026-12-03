using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.UpdateWorkspaceUser;

public sealed record UpdateWorkspaceUserCommand : ICommand
{
    public required Guid WorkspaceId { get; init; }
    public required string UserId { get; init; }
    public required string RoleName { get; init; }
}

public sealed class UpdateWorkspaceUserCommandValidator : AbstractValidator<UpdateWorkspaceUserCommand>
{
    public UpdateWorkspaceUserCommandValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.UserId)
            .NotEmpty();

        RuleFor(x => x.RoleName)
            .NotEmpty()
            .IsRole();
    }
}

public sealed class UpdateWorkspaceUserCommandHandler(ApplicationDbContext dbContext, AccessGuard access) : ICommandHandler<UpdateWorkspaceUserCommand>
{
    public async Task ExecuteAsync(UpdateWorkspaceUserCommand command, CancellationToken ct = default)
    {
        await dbContext.LockWorkspaceMembersAsync(command.WorkspaceId, ct);

        var (workspace, role, _) = await access.RequireWorkspaceAsync(command.WorkspaceId, Permission.ManageWorkspaceMembers, ct);
        var newRole = Enum.Parse<Role>(command.RoleName);

        var workspaceUser = await dbContext.WorkspaceUsers
            .FirstOrDefaultAsync(wu => wu.WorkspaceId == workspace.Id && wu.UserId == command.UserId, ct)
            ?? throw new DomainException(WorkspaceErrors.MemberNotFound);

        if (!PermissionPolicy.CanManage(role, workspaceUser.RoleName) || !PermissionPolicy.CanManage(role, newRole))
        {
            throw new DomainException(WorkspaceErrors.OwnerProtected);
        }

        if (workspaceUser.RoleName == Role.Owner
            && newRole != Role.Owner
            && !await dbContext.WorkspaceUsers.AnyAsync(u => u.WorkspaceId == workspace.Id && u.UserId != workspaceUser.UserId && u.RoleName == Role.Owner, ct))
        {
            throw new DomainException(WorkspaceErrors.LastOwner);
        }

        workspaceUser.RoleName = newRole;

        await dbContext.SaveChangesAsync(ct);
    }
}
