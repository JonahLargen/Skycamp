using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Skycamp.ApiService.Common.Comments;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data;
using Skycamp.ApiService.Data.Messaging;
using Skycamp.ApiService.Data.ProjectManagement;
using Skycamp.Contracts.Events;

namespace Skycamp.ApiService.Features.TodoManagement.UpdateComment;

public sealed record UpdateCommentCommand : ICommand
{
    public required VersionPrecondition ExpectedVersion { get; init; }
    public required Guid CommentId { get; init; }
    public required string Body { get; init; }
}

public sealed class UpdateCommentCommandValidator : AbstractValidator<UpdateCommentCommand>
{
    public UpdateCommentCommandValidator()
    {
        RuleFor(x => x.CommentId)
            .NotEmpty();

        RuleFor(x => x.Body)
            .IsCommentBody();
    }
}

public sealed class UpdateCommentCommandHandler(
    ApplicationDbContext dbContext,
    AccessGuard access,
    IOptions<CommentOptions> options,
    TimeProvider timeProvider) : ICommandHandler<UpdateCommentCommand>
{
    public async Task ExecuteAsync(UpdateCommentCommand command, CancellationToken ct = default)
    {
        var (project, _, user) = await access.RequireProjectOfCommentAsync(command.CommentId, Permission.CommentOnTodos, ct);

        if (project.ArchivedUtc != null)
        {
            throw new DomainException(ProjectErrors.Archived);
        }

        var comment = await dbContext.TodoComments
            .Include(c => c.Mentions)
            .FirstOrDefaultAsync(c => c.Id == command.CommentId && c.DeletedUtc == null, ct)
            ?? throw new DomainException(CommentErrors.NotFound);

        if (comment.AuthorId != user.Id)
        {
            throw new DomainException(CommentErrors.NotAuthor);
        }

        command.ExpectedVersion.Require(comment.RowVersion);

        var now = timeProvider.GetUtcNow().UtcDateTime;

        if (now - comment.CreatedUtc > options.Value.EditWindow)
        {
            throw new DomainException(CommentErrors.EditExpired);
        }

        var body = CommentMarkup.Normalize(command.Body);

        if (body == comment.Body)
        {
            return;
        }

        var mentions = CommentMarkup.FindMentions(body);
        var added = mentions.Except(comment.Mentions.Select(m => m.UserId)).ToList();

        // Someone who was mentioned and has since left may stay, so that the rest remains editable.
        await dbContext.RequireMembersAsync(project.Id, added, ct);

        comment.Body = body;
        comment.EditedUtc = now;
        comment.Mentions.RemoveAll(m => !mentions.Contains(m.UserId));
        comment.Mentions.AddRange(added.Select(id => new TodoCommentMention { UserId = id }));

        var todoText = await dbContext.Todos.Where(t => t.Id == comment.TodoId).Select(t => t.Text).FirstAsync(ct);

        dbContext.OutboxMessages.Add(OutboxMessage.Create(new CommentEditedEventV1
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
