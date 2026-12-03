using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Messaging;
using Skycamp.Contracts.Events;

namespace Skycamp.ApiService.Features.TodoManagement.DeleteComment;

public sealed record DeleteCommentCommand : ICommand
{
    public required VersionPrecondition ExpectedVersion { get; init; }
    public required Guid CommentId { get; init; }
}

public sealed class DeleteCommentCommandValidator : AbstractValidator<DeleteCommentCommand>
{
    public DeleteCommentCommandValidator()
    {
        RuleFor(x => x.CommentId)
            .NotEmpty();
    }
}

// The row stays so that the thread keeps its shape, but the text and mentions go.
public sealed class DeleteCommentCommandHandler(ApplicationDbContext dbContext, AccessGuard access, TimeProvider timeProvider) : ICommandHandler<DeleteCommentCommand>
{
    public async Task ExecuteAsync(DeleteCommentCommand command, CancellationToken ct = default)
    {
        var (project, role, user) = await access.RequireProjectOfCommentAsync(command.CommentId, Permission.CommentOnTodos, ct);

        if (project.ArchivedUtc != null)
        {
            throw new DomainException(ProjectErrors.Archived);
        }

        var comment = await dbContext.TodoComments
            .Include(c => c.Mentions)
            .FirstOrDefaultAsync(c => c.Id == command.CommentId && c.DeletedUtc == null, ct)
            ?? throw new DomainException(CommentErrors.NotFound);

        if (comment.AuthorId != user.Id && !PermissionPolicy.Allows(role, Permission.ModerateComments))
        {
            throw new DomainException(CommentErrors.NotAuthor);
        }

        command.ExpectedVersion.Require(comment.RowVersion);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var todoText = await dbContext.Todos.Where(t => t.Id == comment.TodoId).Select(t => t.Text).FirstAsync(ct);

        comment.Body = "";
        comment.DeletedUtc = now;
        comment.Mentions.Clear();

        dbContext.OutboxMessages.Add(OutboxMessage.Create(new CommentDeletedEventV1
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
    }
}
