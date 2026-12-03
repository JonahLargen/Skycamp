using Skycamp.Web.Api.Boards;
using System.ComponentModel.DataAnnotations;

namespace Skycamp.Web.Components.Boards;

public sealed record DeleteColumnContent(Guid ProjectId, BoardColumn Column, IReadOnlyList<BoardColumn> Targets);

public sealed class DeleteColumnForm
{
    [Required(ErrorMessage = "Choose a column.")]
    public Guid? TargetId { get; set; }
}
