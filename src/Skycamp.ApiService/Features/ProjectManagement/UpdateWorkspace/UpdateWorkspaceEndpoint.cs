using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.ProjectManagement.UpdateWorkspace;

public sealed class UpdateWorkspaceEndpoint : MessageEndpointWithoutResponse<UpdateWorkspaceRequest, UpdateWorkspaceCommand>
{
    public override void Configure()
    {
        Put("/projectmanagement/workspaces/{Id}");
        Version(1);

        Description(b =>
        {
            b.WithName("UpdateWorkspaceV1");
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
            Id = r.Id,
            Name = r.Name,
            Description = r.Description,
            EditUserName = User.GetRequiredUserName()
        };
    }
}

public sealed record UpdateWorkspaceRequest
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
}
