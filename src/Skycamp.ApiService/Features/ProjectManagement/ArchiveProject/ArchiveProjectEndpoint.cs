using FastEndpoints;
using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.ProjectManagement.ArchiveProject;

public sealed class ArchiveProjectEndpoint : MessageEndpointWithoutRequest<ArchiveProjectResponse, ArchiveProjectCommand, ArchiveProjectResult>
{
    public override void Configure()
    {
        Post("/projectmanagement/workspaces/{WorkspaceId}/projects/{ProjectId}/archive");
        Version(1);

        Description(b =>
        {
            b.WithName("ArchiveProjectV1");
        });

        Summary(s =>
        {
            s.Summary = "Archive a project";
            s.Description = "Archives an existing project in the system.";
        });
    }

    public override ArchiveProjectResponse MapFromResult(ArchiveProjectResult e)
    {
        return new ArchiveProjectResponse
        {
            IsArchived = e.IsArchived
        };
    }

    public override ArchiveProjectCommand MapToMessage()
    {
        return new ArchiveProjectCommand
        {
            ProjectId = Route<Guid>("ProjectId"),
            WorkspaceId = Route<Guid>("WorkspaceId"),
            ArchiveUserName = User.GetRequiredUserName(),
        };
    }
}

public sealed class ArchiveProjectResponse
{
    public required bool IsArchived { get; set; }
}
