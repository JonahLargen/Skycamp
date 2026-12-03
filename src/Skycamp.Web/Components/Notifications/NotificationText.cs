using Skycamp.Web.Api.Notifications;
using Skycamp.Web.Services;
using System.Globalization;

namespace Skycamp.Web.Components.Notifications;

public static class NotificationText
{
    // In the order that the preferences show them.
    public static IReadOnlyList<(string Type, string Label)> Types { get; } =
    [
        ("TodoAssigned", "A todo is assigned to me"),
        ("TodoDueSoon", "A todo of mine is due soon"),
        ("Mentioned", "Someone mentions me in a comment"),
        ("RoleChanged", "My role changes"),
        ("ProjectArchived", "A project of mine is archived")
    ];

    public static string Describe(NotificationItem item, DateOnly today)
    {
        var actor = item.ActorDisplayName ?? "Someone";

        return item.Type switch
        {
            "TodoAssigned" => $"{actor} assigned you “{item.Subject}”",
            "TodoDueSoon" => $"“{item.Subject}” is due {DueDay(item.Detail, today)}",
            "Mentioned" => $"{actor} mentioned you on “{item.Subject}”",
            "RoleChanged" => $"{actor} made you {item.Detail} of {item.Subject}",
            "ProjectArchived" => $"{actor} archived {item.Subject}",
            _ => item.Subject
        };
    }

    public static string? Link(NotificationItem item) => item switch
    {
        { ProjectId: { } projectId, TodoId: { } todoId } => $"/projects/{projectId}/todos?todo={todoId}",
        { ProjectId: { } projectId } => $"/projects/{projectId}",
        { WorkspaceId: { } workspaceId } => $"/workspaces/{workspaceId}/members",
        _ => null
    };

    private static string DueDay(string? detail, DateOnly today) =>
        DateOnly.TryParseExact(detail, "O", CultureInfo.InvariantCulture, DateTimeStyles.None, out var due)
            ? (due.DayNumber - today.DayNumber) switch
            {
                0 => "today",
                1 => "tomorrow",
                _ => DateText.Day(due, today)
            }
            : "soon";
}
