using Skycamp.Web.Api.Todos;

namespace Skycamp.Web.Components.Todos;

public enum DueState
{
    Overdue,
    Today,
    NextSevenDays,
    Later,
    NoDate,
    Completed
}

public sealed record TodoGroup(DueState State, IReadOnlyList<TodoItem> Todos)
{
    public string Title => State switch
    {
        DueState.Overdue => "Overdue",
        DueState.Today => "Today",
        DueState.NextSevenDays => "Next 7 days",
        DueState.Later => "Later",
        DueState.NoDate => "No due date",
        _ => "Completed"
    };
}

public static class TodoGroups
{
    public static IReadOnlyList<TodoGroup> Group(IEnumerable<TodoItem> todos, DateOnly today) =>
        [.. todos.GroupBy(todo => GetState(todo, today)).OrderBy(group => group.Key).Select(group => new TodoGroup(group.Key, [.. group]))];

    public static DueState GetState(TodoItem todo, DateOnly today)
    {
        if (todo.IsCompleted)
        {
            return DueState.Completed;
        }

        if (todo.DueDate is not { } due)
        {
            return DueState.NoDate;
        }

        return (due.DayNumber - today.DayNumber) switch
        {
            < 0 => DueState.Overdue,
            0 => DueState.Today,
            <= 7 => DueState.NextSevenDays,
            _ => DueState.Later
        };
    }
}
