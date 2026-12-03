using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;

namespace Skycamp.ApiService.Features.TodoManagement.DeleteComment;

public sealed class DeleteCommentEndpoint : MessageEndpointWithoutResponse<DeleteCommentRequest, DeleteCommentCommand>
{
    public override void Configure()
    {
        Delete("/todomanagement/comments/{CommentId}");
        Version(1);

        Description(b =>
        {
            b.WithName("DeleteCommentV1")
                .ProducesProblemDetails(StatusCodes.Status412PreconditionFailed, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status428PreconditionRequired, Problems.ContentType);
        });

        Summary(s =>
        {
            s.Summary = "Delete a comment";
            s.Description = "Removes the text of a comment and leaves a placeholder. Authors delete their own comments, project admins and owners any.";
        });
    }

    public override DeleteCommentCommand MapToMessage(DeleteCommentRequest r)
    {
        return new DeleteCommentCommand
        {
            ExpectedVersion = VersionPrecondition.FromIfMatch(r.IfMatch),
            CommentId = r.CommentId
        };
    }
}

public sealed record DeleteCommentRequest
{
    [FromHeader("If-Match", IsRequired = false)]
    public string? IfMatch { get; init; }

    public Guid CommentId { get; init; }
}
