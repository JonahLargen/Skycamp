using Skycamp.Contracts.Events;
using System.Globalization;

namespace Skycamp.Web.Services;

public static class FeedFormatter
{
    public static string Format(ProjectEvent projectEvent, DateTime occurredLocal)
    {
        var actor = projectEvent.ActorDisplayName ?? "Someone";
        var at = occurredLocal.ToString("MM/dd/yyyy hh:mm:ss tt", CultureInfo.CurrentCulture);

        var action = projectEvent switch
        {
            ProjectCreatedEventV1 e => $"created project {e.ProjectName}",
            TodoCreatedEventV1 e => $"created todo '{e.Text}' in project {e.ProjectName}",
            TodoCompletedEventV1 e => $"completed todo '{e.Text}' in project {e.ProjectName}",
            TodoUncompletedEventV1 e => $"uncompleted todo '{e.Text}' in project {e.ProjectName}",
            TodoTextEditedEventV1 e => $"edited todo from '{e.OldText}' to '{e.NewText}' in project {e.ProjectName}",
            TodoDueDateChangedEventV1 e => $"changed due date for todo '{e.Text}' from {FormatDate(e.OldDueDate)} to {FormatDate(e.NewDueDate)} in project {e.ProjectName}",
            TodoDeletedEventV1 e => $"deleted todo '{e.Text}' in project {e.ProjectName}",
            _ => $"updated project {projectEvent.ProjectName}"
        };

        return $"{actor} {action} at {at}";
    }

    private static string FormatDate(DateOnly? date) => date?.ToString("MM/dd/yyyy", CultureInfo.CurrentCulture) ?? "none";
}
