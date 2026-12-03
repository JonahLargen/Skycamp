using Skycamp.Contracts.Events;
using Skycamp.Web.Services;

namespace Skycamp.Web.Components.Activities;

// What happened, in parts so that the page can emphasize the subject. Reads "<actor> <verb> <subject> <detail>".
public sealed record ActivitySentence(string Verb, string? Subject = null, string? Detail = null)
{
    public static ActivitySentence For(string activityType, string description) => activityType switch
    {
        "ProjectCreated" => new("created the project"),
        "TodoCreated" => new("added", description),
        "TodoCompleted" => new("completed", description),
        "TodoUncompleted" => new("reopened", description),
        "TodoTextEdited" => new("renamed a todo to", description),
        "TodoDueDateChanged" => new("changed the due date of", description),
        "TodoMoved" => WithTarget("moved", description),
        "TodoDeleted" => new("deleted", description),
        "ProjectArchived" => new("archived the project"),
        "TodoAssigned" => WithTarget("assigned", description),
        "CommentCreated" => new("commented on", description),
        "CommentDeleted" => new("deleted a comment on", description),
        "ProjectRoleChanged" => WithTarget("changed the role of", description),
        _ => new("updated", description)
    };

    public static ActivitySentence For(ProjectEvent projectEvent, DateOnly today) => projectEvent switch
    {
        ProjectCreatedEventV1 => new("created the project"),
        TodoCreatedEventV1 { PrimaryAssigneeDisplayName: { } assignee } e => new("added", e.Text, $"for {assignee}"),
        TodoCreatedEventV1 e => new("added", e.Text),
        TodoCompletedEventV1 e => new("completed", e.Text),
        TodoUncompletedEventV1 e => new("reopened", e.Text),
        TodoTextEditedEventV1 e => new("renamed", e.OldText, $"to “{e.NewText}”"),
        TodoDueDateChangedEventV1 { NewDueDate: { } due } e => new("moved", e.Text, $"to {DateText.Day(due, today)}"),
        TodoDueDateChangedEventV1 e => new("removed the due date of", e.Text),
        TodoMovedEventV1 e => new("moved", e.Text, $"to {e.ToColumnName}"),
        TodoDeletedEventV1 e => new("deleted", e.Text),
        TodoAssignedEventV1 { AssigneeDisplayName: { } assignee } e => new("assigned", e.Text, $"to {assignee}"),
        TodoAssignedEventV1 e => new("assigned", e.Text),
        CommentCreatedEventV1 e => new("commented on", e.TodoText),
        CommentEditedEventV1 e => new("edited a comment on", e.TodoText),
        CommentDeletedEventV1 e => new("deleted a comment on", e.TodoText),
        ProjectArchivedEventV1 => new("archived the project"),
        ProjectDeletedEventV1 => new("deleted the project"),
        ProjectRoleChangedEventV1 e => new("changed the role of", e.UserDisplayName, $"to {e.NewRoleName}"),
        _ => new("updated the project")
    };

    // The API stores these as "<subject> (<target>)".
    private static ActivitySentence WithTarget(string verb, string description)
    {
        var target = description.LastIndexOf(" (", StringComparison.Ordinal);

        return target > 0 && description.EndsWith(')')
            ? new(verb, description[..target], $"to {description[(target + 2)..^1]}")
            : new(verb, description);
    }
}
