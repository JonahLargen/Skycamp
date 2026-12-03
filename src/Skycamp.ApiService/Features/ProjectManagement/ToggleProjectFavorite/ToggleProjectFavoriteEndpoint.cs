using Skycamp.ApiService.Common.Endpoints;
using Skycamp.ApiService.Common.Security;

namespace Skycamp.ApiService.Features.ProjectManagement.ToggleProjectFavorite;

public sealed class ToggleProjectFavoriteEndpoint : MessageEndpointWithoutRequest<ToggleProjectFavoriteResponse, ToggleProjectFavoriteCommand, ToggleProjectFavoriteResult>
{
    public override void Configure()
    {
        Post("/projectmanagement/workspaces/{WorkspaceId}/projects/{ProjectId}/toggle-favorite");
        Version(1);

        Description(b =>
        {
            b.WithName("ToggleProjectFavoriteV1");
        });

        Summary(s =>
        {
            s.Summary = "Toggles a project as favorite.";
            s.Description = "Toggles a project as favorite or unfavorite for the current user.";
        });
    }

    public override ToggleProjectFavoriteResponse MapFromResult(ToggleProjectFavoriteResult e)
    {
        return new ToggleProjectFavoriteResponse
        {
            IsFavorite = e.IsFavorite
        };
    }

    public override ToggleProjectFavoriteCommand MapToMessage()
    {
        return new ToggleProjectFavoriteCommand
        {
            ProjectId = Route<Guid>("ProjectId"),
            WorkspaceId = Route<Guid>("WorkspaceId"),
            UserName = User.GetRequiredUserName(),
        };
    }
}

public sealed record ToggleProjectFavoriteResponse
{
    public required bool IsFavorite { get; set; }
}
