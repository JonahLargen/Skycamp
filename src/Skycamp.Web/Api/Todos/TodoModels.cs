namespace Skycamp.Web.Api.Todos;

public enum TodoStatus
{
    All,
    Open,
    Completed
}

public enum TodoSort
{
    DueDate,
    Created
}

public sealed record TodoQuery
{
    public TodoStatus Status { get; init; }
    public TodoSort Sort { get; init; }
    public bool Descending { get; init; }
    public string? AssigneeId { get; init; }
    public string? Search { get; init; }
    public DateOnly? DueTo { get; init; }
    public int Limit { get; init; } = 50;
}

public sealed record TodoItem
{
    public required Guid Id { get; init; }
    public required string Version { get; init; }
    public required string Text { get; init; }
    public DateOnly? DueDate { get; init; }
    public string? PrimaryAssigneeId { get; init; }
    public string? PrimaryAssigneeDisplayName { get; init; }
    public string? PrimaryAssigneeAvatarUrl { get; init; }
    public string? Notes { get; init; }
    public bool IsCompleted { get; init; }
    public DateTime? CompletedUtc { get; init; }
}

public sealed record TodoPage(List<TodoItem> Todos, string? NextCursor);

public sealed record TodoRequest(string Text, DateOnly? DueDate, string? PrimaryAssigneeId, string? Notes)
{
    // Only for new todos. Without it the API chooses the first column.
    public Guid? ColumnId { get; init; }
}

public sealed record ToggleTodoResponse(bool IsCompleted);
