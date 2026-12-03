using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;
using Skycamp.ApiService.Data.Messaging;
using Skycamp.ApiService.Data.ProjectManagement;
using Skycamp.Contracts.Events;

namespace Skycamp.ApiService.Features.ProjectManagement.CreateProject;

public sealed record CreateProjectCommand : ICommand<CreateProjectResult>
{
    public required Guid WorkspaceId { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public required string CreateUserName { get; set; }
    public required bool IsAllAccess { get; set; }
}

public sealed class CreateProjectCommandValidator : AbstractValidator<CreateProjectCommand>
{
    public CreateProjectCommandValidator()
    {
        RuleFor(x => x.WorkspaceId)
            .NotEmpty();

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.Description)
            .MaximumLength(500)
            .When(x => !string.IsNullOrEmpty(x.Description));

        RuleFor(x => x.CreateUserName)
            .NotEmpty();

        RuleFor(x => x.IsAllAccess)
            .NotNull();
    }
}

public sealed record CreateProjectResult
{
    public required Guid Id { get; set; }
}

public sealed class CreateProjectCommandHandler(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager, TimeProvider timeProvider) : FastEndpoints.CommandHandler<CreateProjectCommand, CreateProjectResult>, ICommandHandler<CreateProjectCommand, CreateProjectResult>
{
    public override async Task<CreateProjectResult> ExecuteAsync(CreateProjectCommand command, CancellationToken ct = default)
    {
        var createUser = await userManager.FindByNameAsync(command.CreateUserName);

        if (createUser == null)
        {
            ThrowError("User does not exist", statusCode: 500);
        }

        var workspace = await dbContext.Workspaces
            .FirstOrDefaultAsync(w => w.Id == command.WorkspaceId, ct);

        if (workspace == null)
        {
            ThrowError("Workspace does not exist", statusCode: 404);
        }

        var workspaceUser = await dbContext.WorkspaceUsers
            .FirstOrDefaultAsync(wu => wu.WorkspaceId == command.WorkspaceId && wu.UserId == createUser.Id, ct);

        if (workspaceUser is not { RoleName: "Owner" or "Admin" or "Member" })
        {
            ThrowError("You do not have access to create projects in this workspace", statusCode: 403);
        }

        var projectResult = await dbContext.Projects.AddAsync(new Project
        {
            WorkspaceId = command.WorkspaceId,
            Name = command.Name.Trim(),
            Description = command.Description?.Trim(),
            CreateUserId = createUser.Id,
            CreatedUtc = timeProvider.GetUtcNow().UtcDateTime,
            LastUpdatedUtc = timeProvider.GetUtcNow().UtcDateTime,
            IsAllAccess = command.IsAllAccess
        }, ct);

        await dbContext.ProjectUsers.AddAsync(new ProjectUser
        {
            ProjectId = projectResult.Entity.Id,
            UserId = createUser.Id,
            RoleName = "Owner",
            JoinedUtc = timeProvider.GetUtcNow().UtcDateTime
        }, ct);

        var outboxMessage = OutboxMessage.Create(new ProjectCreatedEventV1()
        {
            EventId = Guid.CreateVersion7(),
            OccurredUtc = projectResult.Entity.CreatedUtc,
            WorkspaceId = projectResult.Entity.WorkspaceId,
            ProjectId = projectResult.Entity.Id,
            ProjectName = projectResult.Entity.Name,
            ActorUserId = createUser.Id,
            ActorDisplayName = createUser.DisplayName,
            Description = projectResult.Entity.Description,
            IsAllAccess = projectResult.Entity.IsAllAccess
        });

        await dbContext.OutboxMessages.AddAsync(outboxMessage, ct);
        await dbContext.SaveChangesAsync(ct);

        return new CreateProjectResult
        {
            Id = projectResult.Entity.Id
        };
    }
}
