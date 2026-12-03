using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Http;

namespace Skycamp.ApiService.Features.ProjectManagement.DeleteWorkspace;

public sealed class DeleteWorkspaceEndpoint : MessageEndpointWithoutResponse<DeleteWorkspaceRequest, DeleteWorkspaceCommand>
{
    public override void Configure()
    {
        Delete("/projectmanagement/workspaces/{Id}");
        Version(1);

        Description(b =>
        {
            b.WithName("DeleteWorkspaceV1")
                .ProducesProblemDetails(StatusCodes.Status412PreconditionFailed, Problems.ContentType)
                .ProducesProblemDetails(StatusCodes.Status428PreconditionRequired, Problems.ContentType);
        });

        Summary(s =>
        {
            s.Summary = "Delete an existing workspace";
            s.Description = "Deletes a workspace and its projects. Fails while the workspace contains projects that the caller cannot see.";
        });
    }

    public override DeleteWorkspaceCommand MapToMessage(DeleteWorkspaceRequest r)
    {
        return new DeleteWorkspaceCommand
        {
            ExpectedVersion = VersionPrecondition.FromIfMatch(r.IfMatch),
            Id = r.Id
        };
    }
}

public sealed record DeleteWorkspaceRequest
{
    [FromHeader("If-Match", IsRequired = false)]
    public string? IfMatch { get; init; }

    public Guid Id { get; set; }
}
