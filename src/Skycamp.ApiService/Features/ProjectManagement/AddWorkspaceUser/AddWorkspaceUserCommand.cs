using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.AddWorkspaceUser;

public sealed record AddWorkspaceUserCommand : ICommand
{
    public required Guid WorkspaceId { get; init; }
    public required string UserId { get; init; }
    public required string RoleName { get; init; }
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
            .IsRole();
    }
}

public sealed class AddWorkspaceUserCommandHandler(ApplicationDbContext dbContext, AccessGuard access, TimeProvider timeProvider) : ICommandHandler<AddWorkspaceUserCommand>
{
    public async Task ExecuteAsync(AddWorkspaceUserCommand command, CancellationToken ct = default)
    {
        var (workspace, role, _) = await access.RequireWorkspaceAsync(command.WorkspaceId, Permission.ManageWorkspaceMembers, ct);
        var newRole = Enum.Parse<Role>(command.RoleName);

        if (!PermissionPolicy.CanManage(role, newRole))
        {
            throw new DomainException(WorkspaceErrors.OwnerProtected);
        }

        if (!await dbContext.Users.AnyAsync(u => u.Id == command.UserId, ct))
        {
            throw new DomainException(UserErrors.NotFound);
        }

        if (await dbContext.WorkspaceUsers.AnyAsync(wu => wu.WorkspaceId == workspace.Id && wu.UserId == command.UserId, ct))
        {
            throw new DomainException(WorkspaceErrors.AlreadyMember);
        }

        dbContext.WorkspaceUsers.Add(new WorkspaceUser
        {
            WorkspaceId = workspace.Id,
            UserId = command.UserId,
            RoleName = newRole,
            JoinedUtc = timeProvider.GetUtcNow().UtcDateTime
        });

        await dbContext.SaveChangesAsync(ct);
    }
}
