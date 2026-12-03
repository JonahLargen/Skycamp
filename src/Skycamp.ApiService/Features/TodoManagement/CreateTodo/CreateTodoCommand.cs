using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Identity;
using Skycamp.ApiService.Data.Messaging;
using Skycamp.ApiService.Data.ProjectManagement;
using Skycamp.Contracts.Events;

namespace Skycamp.ApiService.Features.TodoManagement.CreateTodo;

public sealed record CreateTodoCommand : ICommand<CreateTodoResult>
{
    public required Guid ProjectId { get; set; }
    public required string Text { get; set; }
    public DateOnly? DueDate { get; set; }
    public string? PrimaryAssigneeId { get; set; }
    public string? Notes { get; set; }
    public required string CreateUserName { get; set; }
}

public sealed class CreateTodoCommandValidator : AbstractValidator<CreateTodoCommand>
{
    public CreateTodoCommandValidator()
    {
        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.Text)
            .NotEmpty()
            .MaximumLength(500);

        RuleFor(x => x.Notes)
            .MaximumLength(2000)
            .When(x => !string.IsNullOrEmpty(x.Notes));

        RuleFor(x => x.CreateUserName)
            .NotEmpty();
    }
}

public sealed record CreateTodoResult
{
    public required Guid Id { get; set; }
}

public sealed class CreateTodoCommandHandler(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager, TimeProvider timeProvider) : FastEndpoints.CommandHandler<CreateTodoCommand, CreateTodoResult>, ICommandHandler<CreateTodoCommand, CreateTodoResult>
{
    public override async Task<CreateTodoResult> ExecuteAsync(CreateTodoCommand command, CancellationToken ct = default)
    {
        var createUser = await userManager.FindByNameAsync(command.CreateUserName);

        if (createUser == null)
        {
            ThrowError("User does not exist", statusCode: 500);
        }

        var project = await dbContext.Projects
            .FirstOrDefaultAsync(p => p.Id == command.ProjectId, ct);

        if (project == null)
        {
            ThrowError("Project does not exist", statusCode: 404);
        }

        var projectUser = await dbContext.ProjectUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(pu => pu.ProjectId == project.Id && pu.UserId == createUser.Id, ct);

        if (projectUser is not { RoleName: "Owner" or "Admin" or "Member" })
        {
            ThrowError("You do not have access to create todos in this project", statusCode: 403);
        }

        ApplicationUser? primaryAssignee = null;

        if (!string.IsNullOrEmpty(command.PrimaryAssigneeId))
        {
            primaryAssignee = await dbContext.ProjectUsers
                .Where(pu => pu.ProjectId == project.Id && pu.UserId == command.PrimaryAssigneeId)
                .Select(pu => pu.User)
                .FirstOrDefaultAsync(ct);

            if (primaryAssignee == null)
            {
                ThrowError("Assignee must be a member of the project", statusCode: 400);
            }
        }

        var todoResult = await dbContext.Todos.AddAsync(new Todo
        {
            ProjectId = command.ProjectId,
            Text = command.Text.Trim(),
            DueDate = command.DueDate,
            PrimaryAssigneeId = primaryAssignee?.Id,
            Notes = command.Notes?.Trim(),
            CreateUserId = createUser.Id,
            CreatedUtc = timeProvider.GetUtcNow().UtcDateTime,
            LastUpdatedUtc = timeProvider.GetUtcNow().UtcDateTime
        }, ct);

        var outboxMessage = OutboxMessage.Create(new TodoCreatedEventV1()
        {
            EventId = Guid.CreateVersion7(),
            OccurredUtc = todoResult.Entity.CreatedUtc,
            WorkspaceId = project.WorkspaceId,
            ProjectId = todoResult.Entity.ProjectId,
            ProjectName = project.Name,
            ActorUserId = createUser.Id,
            ActorDisplayName = createUser.DisplayName,
            TodoId = todoResult.Entity.Id,
            Text = todoResult.Entity.Text,
            DueDate = todoResult.Entity.DueDate,
            PrimaryAssigneeId = todoResult.Entity.PrimaryAssigneeId,
            PrimaryAssigneeDisplayName = primaryAssignee?.DisplayName,
            Notes = todoResult.Entity.Notes
        });

        await dbContext.OutboxMessages.AddAsync(outboxMessage, ct);
        await dbContext.SaveChangesAsync(ct);

        return new CreateTodoResult
        {
            Id = todoResult.Entity.Id
        };
    }
}
