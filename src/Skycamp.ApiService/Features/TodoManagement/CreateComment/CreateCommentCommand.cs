using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Comments;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Messaging;
using Skycamp.ApiService.Data.ProjectManagement;
using Skycamp.Contracts.Events;

namespace Skycamp.ApiService.Features.TodoManagement.CreateComment;

public sealed record CreateCommentCommand : ICommand<CreateCommentResult>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; }
    public required Guid TodoId { get; init; }
    public required string Body { get; init; }
}

public sealed class CreateCommentCommandValidator : AbstractValidator<CreateCommentCommand>
{
    public CreateCommentCommandValidator()
    {
        RuleFor(x => x.TodoId)
            .NotEmpty();

        RuleFor(x => x.Body)
            .IsCommentBody();
    }
}

public sealed record CreateCommentResult(Guid Id);

public sealed class CreateCommentCommandHandler(ApplicationDbContext dbContext, AccessGuard access, TimeProvider timeProvider)
    : ICommandHandler<CreateCommentCommand, CreateCommentResult>
{
    public async Task<CreateCommentResult> ExecuteAsync(CreateCommentCommand command, CancellationToken ct = default)
    {
        var (project, _, user) = await access.RequireProjectOfTodoAsync(command.TodoId, Permission.CommentOnTodos, ct);

        if (project.ArchivedUtc != null)
        {
            throw new DomainException(ProjectErrors.Archived);
        }

        var todoText = await dbContext.Todos.Where(t => t.Id == command.TodoId).Select(t => t.Text).FirstOrDefaultAsync(ct)
            ?? throw new DomainException(TodoErrors.NotFound);
        var body = CommentMarkup.Normalize(command.Body);
        var mentions = CommentMarkup.FindMentions(body);

        await dbContext.RequireMembersAsync(project.Id, mentions, ct);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var comment = new TodoComment
        {
            TodoId = command.TodoId,
            AuthorId = user.Id,
            Body = body,
            CreatedUtc = now,
            Mentions = [.. mentions.Select(id => new TodoCommentMention { UserId = id })]
        };

        dbContext.TodoComments.Add(comment);
        dbContext.OutboxMessages.Add(OutboxMessage.Create(new CommentCreatedEventV1
        {
            EventId = Guid.CreateVersion7(),
            OccurredUtc = now,
            WorkspaceId = project.WorkspaceId,
            ProjectId = project.Id,
            ProjectName = project.Name,
            ActorUserId = user.Id,
            ActorDisplayName = user.DisplayName,
            CommentId = comment.Id,
            TodoId = comment.TodoId,
            TodoText = todoText
        }));

        await dbContext.SaveChangesAsync(ct);

        return new CreateCommentResult(comment.Id);
    }
}
