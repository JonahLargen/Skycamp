using Skycamp.Web.Api.Projects;

namespace Skycamp.Web.Components.Projects;

public enum ProjectHealth
{
    NotScheduled,
    Upcoming,
    OnTrack,
    AtRisk,
    Overdue,
    Complete,
    Archived
}

public static class ProjectHealthRules
{
    // How far progress may fall behind the elapsed share of the schedule.
    private const decimal Tolerance = 0.15m;

    public static ProjectHealth GetHealth(this IProjectSchedule project, DateOnly today)
    {
        if (project.ArchivedUtc is not null)
        {
            return ProjectHealth.Archived;
        }

        if (project.Progress >= 1)
        {
            return ProjectHealth.Complete;
        }

        if (project.EndDate < today)
        {
            return ProjectHealth.Overdue;
        }

        if (project.StartDate is not { } start || project.EndDate is not { } end)
        {
            return ProjectHealth.NotScheduled;
        }

        if (start > today)
        {
            return ProjectHealth.Upcoming;
        }

        // The last day counts, so a project of one day does not divide by zero.
        var elapsed = (decimal)(today.DayNumber - start.DayNumber) / (end.DayNumber - start.DayNumber + 1);

        return project.Progress + Tolerance < elapsed ? ProjectHealth.AtRisk : ProjectHealth.OnTrack;
    }
}
