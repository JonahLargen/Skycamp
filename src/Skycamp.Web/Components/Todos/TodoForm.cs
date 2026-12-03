using Skycamp.Web.Api.Projects;
using Skycamp.Web.Api.Todos;
using System.ComponentModel.DataAnnotations;

namespace Skycamp.Web.Components.Todos;

public sealed record TodoEditorContent(Guid ProjectId, TodoItem? Todo, IReadOnlyList<ProjectMember> People, Guid? ColumnId = null);

public sealed class TodoForm
{
    [Required(ErrorMessage = "Enter what needs to be done.")]
    [MaxLength(500, ErrorMessage = "Use at most 500 characters.")]
    public string Text { get; set; } = "";

    public DateOnly? DueDate { get; set; }

    public string? AssigneeId { get; set; }

    [MaxLength(2000, ErrorMessage = "Use at most 2000 characters.")]
    public string? Notes { get; set; }

    public static TodoForm From(TodoItem todo) => new()
    {
        Text = todo.Text,
        DueDate = todo.DueDate,
        AssigneeId = todo.PrimaryAssigneeId,
        Notes = todo.Notes
    };
}
