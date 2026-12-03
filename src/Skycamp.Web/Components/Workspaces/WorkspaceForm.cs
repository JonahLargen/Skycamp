using Skycamp.Web.Api.Workspaces;
using System.ComponentModel.DataAnnotations;

namespace Skycamp.Web.Components.Workspaces;

public sealed record WorkspaceEditorContent(WorkspaceItem? Workspace);

public sealed class WorkspaceForm
{
    [Required(ErrorMessage = "Enter a name.")]
    [MaxLength(100, ErrorMessage = "Use at most 100 characters.")]
    public string Name { get; set; } = "";

    [MaxLength(500, ErrorMessage = "Use at most 500 characters.")]
    public string? Description { get; set; }

    public static WorkspaceForm From(WorkspaceItem workspace) => new() { Name = workspace.Name, Description = workspace.Description };
}
