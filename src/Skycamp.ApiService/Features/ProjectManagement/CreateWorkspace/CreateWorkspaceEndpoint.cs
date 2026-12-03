using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Errors;

namespace Skycamp.ApiService.Features.ProjectManagement.CreateWorkspace;

public sealed class CreateWorkspaceEndpoint : MessageEndpoint<CreateWorkspaceRequest, CreateWorkspaceResponse, CreateWorkspaceCommand, CreateWorkspaceResult>
{
    public override void Configure()
    {
        Post("/projectmanagement/workspaces");
        Version(1);

        Description(b =>
        {
            b.WithName("CreateWorkspaceV1")
                .ProducesProblemDetails(StatusCodes.Status409Conflict, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status422UnprocessableEntity, Problems.ContentType);
        });

        Summary(s =>
        {
            s.Summary = "Create a new workspace";
            s.Description = "Creates a new workspace in the system.";
        });
    }

    public override CreateWorkspaceResponse MapFromResult(CreateWorkspaceResult e)
    {
        return new CreateWorkspaceResponse
        {
            Id = e.Id
        };
    }

    public override CreateWorkspaceCommand MapToMessage(CreateWorkspaceRequest r)
    {
        return new CreateWorkspaceCommand
        {
            IdempotencyKey = r.IdempotencyKey,
            Name = r.Name,
            Description = r.Description
        };
    }
}

public sealed record CreateWorkspaceRequest
{
    [FromHeader("Idempotency-Key", IsRequired = false)]
    public string? IdempotencyKey { get; init; }

    public required string Name { get; set; }
    public string? Description { get; set; }
}

public sealed record CreateWorkspaceResponse
{
    public required Guid Id { get; set; }
}
