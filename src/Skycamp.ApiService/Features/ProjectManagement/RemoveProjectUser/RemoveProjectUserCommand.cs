using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Features.ProjectManagement.RemoveProjectUser;

public sealed record RemoveProjectUserCommand : ICommand
{
    public required Guid WorkspaceId { get; init; }
    public required Guid ProjectId { get; init; }
    public required string UserId { get; init; }
}

public sealed class RemoveProjectUserCommandValidator : AbstractValidator<RemoveProjectUserCommand>
{
    public RemoveProjectUserCommandValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.UserId)
            .NotEmpty();
    }
}

public sealed class RemoveProjectUserCommandHandler(ApplicationDbContext dbContext, AccessGuard access) : ICommandHandler<RemoveProjectUserCommand>
{
    public async Task ExecuteAsync(RemoveProjectUserCommand command, CancellationToken ct = default)
    {
        await dbContext.LockProjectMembersAsync(command.ProjectId, ct);

        var (project, role, _) = await access.RequireProjectAsync(command.WorkspaceId, command.ProjectId, Permission.ManageProjectMembers, ct);

        var projectUser = await dbContext.ProjectUsers
            .FirstOrDefaultAsync(pu => pu.ProjectId == project.Id && pu.UserId == command.UserId, ct)
            ?? throw new DomainException(ProjectErrors.MemberNotFound);

        if (!PermissionPolicy.CanManage(role, projectUser.RoleName))
        {
            throw new DomainException(ProjectErrors.OwnerProtected);
        }

        if (projectUser.RoleName == Role.Owner
            && !await dbContext.ProjectUsers.AnyAsync(u => u.ProjectId == project.Id && u.UserId != projectUser.UserId && u.RoleName == Role.Owner, ct))
        {
            throw new DomainException(ProjectErrors.LastOwner);
        }

        dbContext.ProjectUsers.Remove(projectUser);

        await dbContext.SaveChangesAsync(ct);
    }
}
