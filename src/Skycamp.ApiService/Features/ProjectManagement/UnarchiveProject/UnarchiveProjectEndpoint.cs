using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.ProjectManagement.UnarchiveProject;

public sealed class UnarchiveProjectEndpoint : MessageEndpointWithoutRequest<UnarchiveProjectResponse, UnarchiveProjectCommand, UnarchiveProjectResult>
{
    public override void Configure()
    {
        Post("/projectmanagement/workspaces/{WorkspaceId}/projects/{ProjectId}/unarchive");
        Version(1);

        Description(b =>
        {
            b.WithName("UnarchiveProjectV1");
        });

        Summary(s =>
        {
            s.Summary = "Unarchives a project.";
            s.Description = "Unarchives an existing project in the system.";
        });
    }

    public override UnarchiveProjectResponse MapFromResult(UnarchiveProjectResult e)
    {
        return new UnarchiveProjectResponse
        {
            IsArchived = e.IsArchived
        };
    }

    public override UnarchiveProjectCommand MapToMessage()
    {
        return new UnarchiveProjectCommand
        {
            ProjectId = Route<Guid>("ProjectId"),
            WorkspaceId = Route<Guid>("WorkspaceId"),
            UnarchiveUserName = User.GetRequiredUserName(),
        };
    }
}

public sealed record UnarchiveProjectResponse
{
    public required bool IsArchived { get; set; }
}
