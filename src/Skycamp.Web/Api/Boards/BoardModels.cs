using Skycamp.Web.Api.Todos;

namespace Skycamp.Web.Api.Boards;

public sealed record Board(List<BoardColumn> Columns);

public sealed record BoardColumn
{
    public required Guid Id { get; init; }
    public required string Version { get; init; }
    public required string Name { get; init; }
    public bool IsDone { get; init; }
    public int? WipLimit { get; init; }

    // Can be more than the cards listed.
    public int CardCount { get; init; }
    public List<TodoItem> Cards { get; init; } = [];

    public bool IsFull => CardCount >= WipLimit;
}

public sealed record BoardColumnRequest(string Name, int? WipLimit);

public sealed record ColumnOrderRequest(IReadOnlyList<Guid> ColumnIds);

public sealed record MoveTodoRequest(Guid ColumnId, Guid? PreviousTodoId, Guid? NextTodoId);

public sealed record MoveTodoResponse(string Version, bool IsCompleted);
