using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.ProjectManagement.CreateWorkspace;

public sealed class CreateWorkspaceEndpoint : MessageEndpoint<CreateWorkspaceRequest, CreateWorkspaceResponse, CreateWorkspaceCommand, CreateWorkspaceResult>
{
    public override void Configure()
    {
        Post("/projectmanagement/workspaces");
        Version(1);

        Description(b =>
        {
            b.WithName("CreateWorkspaceV1");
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
            Name = r.Name,
            Description = r.Description,
            CreateUserName = User.GetRequiredUserName()
        };
    }
}

public sealed record CreateWorkspaceRequest
{
    public required string Name { get; set; }
    public string? Description { get; set; }
}

public sealed record CreateWorkspaceResponse
{
    public required Guid Id { get; set; }
}
