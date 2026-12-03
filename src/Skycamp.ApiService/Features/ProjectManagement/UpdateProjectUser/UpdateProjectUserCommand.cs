using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.UpdateProjectUser;

public sealed record UpdateProjectUserCommand : ICommand
{
    public required Guid WorkspaceId { get; init; }
    public required Guid ProjectId { get; init; }
    public required string UserId { get; init; }
    public required string RoleName { get; init; }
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
            .IsRole();
    }
}

public sealed class UpdateProjectUserCommandHandler(ApplicationDbContext dbContext, AccessGuard access) : ICommandHandler<UpdateProjectUserCommand>
{
    public async Task ExecuteAsync(UpdateProjectUserCommand command, CancellationToken ct = default)
    {
        await dbContext.LockProjectMembersAsync(command.ProjectId, ct);

        var (project, role, _) = await access.RequireProjectAsync(command.WorkspaceId, command.ProjectId, Permission.ManageProjectMembers, ct);
        var newRole = Enum.Parse<Role>(command.RoleName);

        var projectUser = await dbContext.ProjectUsers
            .FirstOrDefaultAsync(pu => pu.ProjectId == project.Id && pu.UserId == command.UserId, ct)
            ?? throw new DomainException(ProjectErrors.MemberNotFound);

        if (!PermissionPolicy.CanManage(role, projectUser.RoleName) || !PermissionPolicy.CanManage(role, newRole))
        {
            throw new DomainException(ProjectErrors.OwnerProtected);
        }

        if (projectUser.RoleName == Role.Owner
            && newRole != Role.Owner
            && !await dbContext.ProjectUsers.AnyAsync(u => u.ProjectId == project.Id && u.UserId != projectUser.UserId && u.RoleName == Role.Owner, ct))
        {
            throw new DomainException(ProjectErrors.LastOwner);
        }

        projectUser.RoleName = newRole;

        await dbContext.SaveChangesAsync(ct);
    }
}
