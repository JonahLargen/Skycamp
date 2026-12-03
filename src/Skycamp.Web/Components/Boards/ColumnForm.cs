using Skycamp.Web.Api.Boards;
using System.ComponentModel.DataAnnotations;

namespace Skycamp.Web.Components.Boards;

public sealed record ColumnEditorContent(Guid ProjectId, BoardColumn? Column);

public sealed class ColumnForm
{
    [Required(ErrorMessage = "Enter a name.")]
    [MaxLength(50, ErrorMessage = "Use at most 50 characters.")]
    public string Name { get; set; } = "";

    [Range(1, 1000, ErrorMessage = "Enter a limit from 1 to 1000.")]
    public int? WipLimit { get; set; }

    public static ColumnForm From(BoardColumn column) => new() { Name = column.Name, WipLimit = column.WipLimit };
}
