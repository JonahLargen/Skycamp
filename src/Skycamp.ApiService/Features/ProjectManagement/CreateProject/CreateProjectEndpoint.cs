using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Errors;

namespace Skycamp.ApiService.Features.ProjectManagement.CreateProject;

public sealed class CreateProjectEndpoint : MessageEndpoint<CreateProjectRequest, CreateProjectResponse, CreateProjectCommand, CreateProjectResult>
{
    public override void Configure()
    {
        Post("/projectmanagement/workspaces/{WorkspaceId}/projects");
        Version(1);

        Description(b =>
        {
            b.WithName("CreateProjectV1")
                .ProducesProblemDetails(StatusCodes.Status409Conflict, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status422UnprocessableEntity, Problems.ContentType);
        });

        Summary(s =>
        {
            s.Summary = "Create a new project";
            s.Description = "Creates a new project in the system.";
        });
    }

    public override CreateProjectResponse MapFromResult(CreateProjectResult e)
    {
        return new CreateProjectResponse
        {
            Id = e.Id
        };
    }

    public override CreateProjectCommand MapToMessage(CreateProjectRequest r)
    {
        return new CreateProjectCommand
        {
            IdempotencyKey = r.IdempotencyKey,
            WorkspaceId = r.WorkspaceId,
            Name = r.Name,
            Description = r.Description,
            IsAllAccess = r.IsAllAccess
        };
    }
}

public sealed class CreateProjectRequest
{
    [FromHeader("Idempotency-Key", IsRequired = false)]
    public string? IdempotencyKey { get; init; }

    public Guid WorkspaceId { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public bool IsAllAccess { get; set; }
}

public sealed class CreateProjectResponse
{
    public required Guid Id { get; set; }
}
