using Skycamp.Web.Api.Projects;
using System.ComponentModel.DataAnnotations;

namespace Skycamp.Web.Components.Projects;

public sealed class ProjectForm
{
    [Required(ErrorMessage = "Enter a name.")]
    [MaxLength(100, ErrorMessage = "Use at most 100 characters.")]
    public string Name { get; set; } = "";

    [MaxLength(500, ErrorMessage = "Use at most 500 characters.")]
    public string? Description { get; set; }

    public bool IsAllAccess { get; set; }

    public static ProjectForm From(ProjectDetails project) => new()
    {
        Name = project.Name,
        Description = project.Description,
        IsAllAccess = project.IsAllAccess
    };
}

public sealed record ProjectEditorContent(Guid WorkspaceId, Guid? ProjectId, string? Version, ProjectForm Form)
{
    public static ProjectEditorContent New(Guid workspaceId) => new(workspaceId, null, null, new ProjectForm());

    public static ProjectEditorContent Edit(Guid workspaceId, ProjectItem project) => new(workspaceId, project.Id, project.Version, new ProjectForm
    {
        Name = project.Name,
        Description = project.Description,
        IsAllAccess = project.IsAllAccess
    });

    public static ProjectEditorContent Edit(Guid workspaceId, ProjectDetails project) =>
        new(workspaceId, project.Id, project.Version, ProjectForm.From(project));
}
