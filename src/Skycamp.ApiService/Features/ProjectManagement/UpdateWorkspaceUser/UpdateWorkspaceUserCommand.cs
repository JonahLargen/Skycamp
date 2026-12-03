using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Messaging;
using Skycamp.ApiService.Data.ProjectManagement;
using Skycamp.Contracts.Events;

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

public sealed class UpdateWorkspaceUserCommandHandler(ApplicationDbContext dbContext, AccessGuard access, TimeProvider timeProvider) : ICommandHandler<UpdateWorkspaceUserCommand>
{
    public async Task ExecuteAsync(UpdateWorkspaceUserCommand command, CancellationToken ct = default)
    {
        await dbContext.LockWorkspaceMembersAsync(command.WorkspaceId, ct);

        var (workspace, role, user) = await access.RequireWorkspaceAsync(command.WorkspaceId, Permission.ManageWorkspaceMembers, ct);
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

        if (workspaceUser.RoleName != newRole)
        {
            dbContext.OutboxMessages.Add(OutboxMessage.Create(new WorkspaceRoleChangedEventV1
            {
                EventId = Guid.CreateVersion7(),
                OccurredUtc = timeProvider.GetUtcNow().UtcDateTime,
                WorkspaceId = workspace.Id,
                WorkspaceName = workspace.Name,
                ActorUserId = user.Id,
                ActorDisplayName = user.DisplayName,
                UserId = workspaceUser.UserId,
                OldRoleName = workspaceUser.RoleName.ToString(),
                NewRoleName = newRole.ToString()
            }));
        }

        workspaceUser.RoleName = newRole;

        await dbContext.SaveChangesAsync(ct);
    }
}
