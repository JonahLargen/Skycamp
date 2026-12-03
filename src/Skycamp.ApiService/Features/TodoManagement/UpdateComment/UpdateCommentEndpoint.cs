using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;

namespace Skycamp.ApiService.Features.TodoManagement.UpdateComment;

public sealed class UpdateCommentEndpoint : MessageEndpointWithoutResponse<UpdateCommentRequest, UpdateCommentCommand>
{
    public override void Configure()
    {
        Put("/todomanagement/comments/{CommentId}");
        Version(1);

        Description(b =>
        {
            b.WithName("UpdateCommentV1")
                .ProducesProblemDetails(StatusCodes.Status409Conflict, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status412PreconditionFailed, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status428PreconditionRequired, Problems.ContentType);
        });

        Summary(s =>
        {
            s.Summary = "Update a comment";
            s.Description = "Replaces the body of a comment. Only its author can do that, and only for a limited time.";
        });
    }

    public override UpdateCommentCommand MapToMessage(UpdateCommentRequest r)
    {
        return new UpdateCommentCommand
        {
            ExpectedVersion = VersionPrecondition.FromIfMatch(r.IfMatch),
            CommentId = r.CommentId,
            Body = r.Body
        };
    }
}

public sealed record UpdateCommentRequest
{
    [FromHeader("If-Match", IsRequired = false)]
    public string? IfMatch { get; init; }

    public Guid CommentId { get; init; }
    public string Body { get; init; } = null!;
}
