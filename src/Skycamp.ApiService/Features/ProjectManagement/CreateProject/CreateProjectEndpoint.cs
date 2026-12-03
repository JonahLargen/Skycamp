using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.ProjectManagement.CreateProject;

public sealed class CreateProjectEndpoint : MessageEndpoint<CreateProjectRequest, CreateProjectResponse, CreateProjectCommand, CreateProjectResult>
{
    public override void Configure()
    {
        Post("/projectmanagement/workspaces/{WorkspaceId}/projects");
        Version(1);

        Description(b =>
        {
            b.WithName("CreateProjectV1");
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
            WorkspaceId = r.WorkspaceId,
            Name = r.Name,
            Description = r.Description,
            CreateUserName = User.GetRequiredUserName(),
            IsAllAccess = r.IsAllAccess
        };
    }
}

public sealed class CreateProjectRequest
{
    public Guid WorkspaceId { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public bool IsAllAccess { get; set; }
}

public sealed class CreateProjectResponse
{
    public required Guid Id { get; set; }
}
