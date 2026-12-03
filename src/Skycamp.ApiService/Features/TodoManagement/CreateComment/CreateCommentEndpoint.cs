using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Errors;

namespace Skycamp.ApiService.Features.TodoManagement.CreateComment;

public sealed class CreateCommentEndpoint : MessageEndpoint<CreateCommentRequest, CreateCommentResponse, CreateCommentCommand, CreateCommentResult>
{
    public override void Configure()
    {
        Post("/todomanagement/todos/{TodoId}/comments");
        Version(1);

        Description(b =>
        {
            b.WithName("CreateCommentV1")
                .ProducesProblemDetails(StatusCodes.Status409Conflict, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status422UnprocessableEntity, Problems.ContentType);
        });

        Summary(s =>
        {
            s.Summary = "Comment on a todo";
            s.Description = "Adds a comment. The body is plain text with **bold**, *italic*, `code`, web addresses and mentions of project members as @{user id}.";
        });
    }

    public override CreateCommentResponse MapFromResult(CreateCommentResult e)
    {
        return new CreateCommentResponse
        {
            Id = e.Id
        };
    }

    public override CreateCommentCommand MapToMessage(CreateCommentRequest r)
    {
        return new CreateCommentCommand
        {
            IdempotencyKey = r.IdempotencyKey,
            TodoId = r.TodoId,
            Body = r.Body
        };
    }
}

public sealed record CreateCommentRequest
{
    [FromHeader("Idempotency-Key", IsRequired = false)]
    public string? IdempotencyKey { get; init; }

    public Guid TodoId { get; init; }
    public string Body { get; init; } = null!;
}

public sealed record CreateCommentResponse
{
    public required Guid Id { get; init; }
}
