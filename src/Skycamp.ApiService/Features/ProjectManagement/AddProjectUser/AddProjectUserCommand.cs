using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.AddProjectUser;

public sealed record AddProjectUserCommand : ICommand
{
    public required Guid WorkspaceId { get; init; }
    public required Guid ProjectId { get; init; }
    public required string UserId { get; init; }
    public required string RoleName { get; init; }
}

public sealed class AddProjectUserCommandValidator : AbstractValidator<AddProjectUserCommand>
{
    public AddProjectUserCommandValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.UserId)
            .NotEmpty();

        RuleFor(x => x.RoleName)
            .NotEmpty()
            .IsRole();
    }
}

public sealed class AddProjectUserCommandHandler(ApplicationDbContext dbContext, AccessGuard access, TimeProvider timeProvider) : ICommandHandler<AddProjectUserCommand>
{
    public async Task ExecuteAsync(AddProjectUserCommand command, CancellationToken ct = default)
    {
        // Keeps the member from being removed from the workspace until this is committed.
        await dbContext.LockWorkspaceMembersAsync(command.WorkspaceId, ct);

        var (project, role, _) = await access.RequireProjectAsync(command.WorkspaceId, command.ProjectId, Permission.ManageProjectMembers, ct);
        var newRole = Enum.Parse<Role>(command.RoleName);

        if (!PermissionPolicy.CanManage(role, newRole))
        {
            throw new DomainException(ProjectErrors.OwnerProtected);
        }

        if (!await dbContext.WorkspaceUsers.AnyAsync(wu => wu.WorkspaceId == project.WorkspaceId && wu.UserId == command.UserId, ct))
        {
            throw new DomainException(ProjectErrors.WorkspaceMembershipRequired);
        }

        if (await dbContext.ProjectUsers.AnyAsync(pu => pu.ProjectId == project.Id && pu.UserId == command.UserId, ct))
        {
            throw new DomainException(ProjectErrors.AlreadyMember);
        }

        dbContext.ProjectUsers.Add(new ProjectUser
        {
            ProjectId = project.Id,
            UserId = command.UserId,
            RoleName = newRole,
            JoinedUtc = timeProvider.GetUtcNow().UtcDateTime
        });

        await dbContext.SaveChangesAsync(ct);
    }
}
