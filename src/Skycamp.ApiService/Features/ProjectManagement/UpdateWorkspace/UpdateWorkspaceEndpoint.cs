using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;

namespace Skycamp.ApiService.Features.ProjectManagement.UpdateWorkspace;

public sealed class UpdateWorkspaceEndpoint : MessageEndpointWithoutResponse<UpdateWorkspaceRequest, UpdateWorkspaceCommand>
{
    public override void Configure()
    {
        Put("/projectmanagement/workspaces/{Id}");
        Version(1);

        Description(b =>
        {
            b.WithName("UpdateWorkspaceV1")
                .ProducesProblemDetails(StatusCodes.Status412PreconditionFailed, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status428PreconditionRequired, Problems.ContentType);
        });

        Summary(s =>
        {
            s.Summary = "Edit an existing workspace";
            s.Description = "Edits an existing workspace in the system.";
        });
    }

    public override UpdateWorkspaceCommand MapToMessage(UpdateWorkspaceRequest r)
    {
        return new UpdateWorkspaceCommand
        {
            ExpectedVersion = VersionPrecondition.FromIfMatch(r.IfMatch),
            Id = r.Id,
            Name = r.Name,
            Description = r.Description
        };
    }
}

public sealed record UpdateWorkspaceRequest
{
    [FromHeader("If-Match", IsRequired = false)]
    public string? IfMatch { get; init; }

    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
}
