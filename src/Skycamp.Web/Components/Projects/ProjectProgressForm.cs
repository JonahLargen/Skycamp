using Skycamp.Web.Api.Projects;
using System.ComponentModel.DataAnnotations;

namespace Skycamp.Web.Components.Projects;

public sealed record ProjectProgressContent(Guid WorkspaceId, ProjectDetails Project);

public sealed class ProjectProgressForm
{
    [Range(0, 100, ErrorMessage = "Enter a value from 0 to 100.")]
    public int Percent { get; set; }

    public static ProjectProgressForm From(ProjectDetails project) => new() { Percent = (int)Math.Round(project.Progress * 100) };
}
