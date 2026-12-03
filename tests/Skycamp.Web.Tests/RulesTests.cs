using Skycamp.Contracts.Events;
using Skycamp.Web.Api;
using Skycamp.Web.Api.Projects;
using Skycamp.Web.Api.Todos;
using Skycamp.Web.Components.Activities;
using Skycamp.Web.Components.Projects;
using Skycamp.Web.Components.Todos;
using Skycamp.Web.Services;
using System.Globalization;

namespace Skycamp.Web.Tests;

public sealed class RulesTests
{
    private static readonly DateOnly _today = new(2026, 12, 3);

    public RulesTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    }

    [Theory]
    [InlineData(null, null, 0, ProjectHealth.NotScheduled)]
    [InlineData(-10, null, 0, ProjectHealth.NotScheduled)]
    [InlineData(5, 20, 0, ProjectHealth.Upcoming)]
    [InlineData(-10, 9, 0.5, ProjectHealth.OnTrack)]
    [InlineData(-10, 9, 0.36, ProjectHealth.OnTrack)]
    [InlineData(-10, 9, 0.34, ProjectHealth.AtRisk)]
    [InlineData(0, 0, 0, ProjectHealth.OnTrack)]
    [InlineData(-10, -1, 0.9, ProjectHealth.Overdue)]
    [InlineData(null, -1, 0.9, ProjectHealth.Overdue)]
    [InlineData(-10, -1, 1, ProjectHealth.Complete)]
    public void Health_follows_schedule_and_progress(int? start, int? end, double progress, ProjectHealth expected)
    {
        var project = new Schedule((decimal)progress, Day(start), Day(end), null);

        Assert.Equal(expected, project.GetHealth(_today));
        Assert.Equal(ProjectHealth.Archived, (project with { ArchivedUtc = DateTime.UnixEpoch }).GetHealth(_today));
    }

    [Theory]
    [InlineData(-1, DueState.Overdue)]
    [InlineData(0, DueState.Today)]
    [InlineData(1, DueState.NextSevenDays)]
    [InlineData(7, DueState.NextSevenDays)]
    [InlineData(8, DueState.Later)]
    [InlineData(null, DueState.NoDate)]
    public void Todos_are_grouped_by_due_date(int? due, DueState expected)
    {
        var todo = new TodoItem { Id = Guid.Empty, Version = "", Text = "", DueDate = Day(due) };

        Assert.Equal(expected, TodoGroups.GetState(todo, _today));
        Assert.Equal(DueState.Completed, TodoGroups.GetState(todo with { IsCompleted = true }, _today));
    }

    [Fact]
    public void Groups_come_in_order_of_urgency_and_keep_the_order_of_their_todos()
    {
        var groups = TodoGroups.Group([Todo("a", 3), Todo("b", null), Todo("c", -2), Todo("d", 2)], _today);

        Assert.Equal([DueState.Overdue, DueState.NextSevenDays, DueState.NoDate], groups.Select(group => group.State));
        Assert.Equal(["a", "d"], groups[1].Todos.Select(todo => todo.Text));

        static TodoItem Todo(string text, int? due) => new() { Id = Guid.NewGuid(), Version = "", Text = text, DueDate = Day(due) };
    }

    [Theory]
    [InlineData(0, "Today")]
    [InlineData(1, "Tomorrow")]
    [InlineData(-1, "Yesterday")]
    [InlineData(4, "Monday")]
    [InlineData(7, "Dec 10")]
    [InlineData(-3, "Nov 30")]
    [InlineData(30, "Jan 2, 2027")]
    public void Days_near_today_are_relative(int days, string expected)
    {
        Assert.Equal(expected, DateText.RelativeDay(_today.AddDays(days), _today));
    }

    [Theory]
    [InlineData(0, "just now")]
    [InlineData(-0.5, "just now")]
    [InlineData(12, "12 min ago")]
    [InlineData(90, "Today at 8:30 AM")]
    [InlineData(24 * 60, "Yesterday at 10:00 AM")]
    [InlineData(5 * 24 * 60, "Nov 28 at 10:00 AM")]
    public void Recent_moments_are_relative(double minutesAgo, string expected)
    {
        var now = new DateTime(2026, 12, 3, 10, 0, 0, DateTimeKind.Unspecified);

        Assert.Equal(expected, DateText.Moment(now.AddMinutes(-minutesAgo), now));
    }

    [Fact]
    public void Feed_events_read_as_sentences()
    {
        Assert.Equal(new ActivitySentence("added", "Book the van", "for Bob"), ActivitySentence.For(
            new TodoCreatedEventV1
            {
                EventId = Guid.Empty,
                OccurredUtc = default,
                WorkspaceId = Guid.Empty,
                ProjectId = Guid.Empty,
                ProjectName = "Office Move",
                ActorUserId = "user-1",
                TodoId = Guid.Empty,
                Text = "Book the van",
                PrimaryAssigneeDisplayName = "Bob"
            },
            _today));

        Assert.Equal(new ActivitySentence("deleted the project"), ActivitySentence.For(
            new ProjectDeletedEventV1
            {
                EventId = Guid.Empty,
                OccurredUtc = default,
                WorkspaceId = Guid.Empty,
                ProjectId = Guid.Empty,
                ProjectName = "Office Move",
                ActorUserId = "user-1",
                IsAllAccess = false,
                MemberUserIds = []
            },
            _today));

        Assert.Equal(new ActivitySentence("moved", "Book the van", "to Dec 5"), ActivitySentence.For(
            new TodoDueDateChangedEventV1
            {
                EventId = Guid.Empty,
                OccurredUtc = default,
                WorkspaceId = Guid.Empty,
                ProjectId = Guid.Empty,
                ProjectName = "Office Move",
                ActorUserId = "user-1",
                TodoId = Guid.Empty,
                Text = "Book the van",
                NewDueDate = _today.AddDays(2)
            },
            _today));
    }

    [Theory]
    [InlineData("Owner", "Owner", true)]
    [InlineData("Admin", "Owner", false)]
    [InlineData("Admin", "Member", true)]
    [InlineData("Member", "Viewer", false)]
    public void Only_owners_manage_owners(string actor, string target, bool expected)
    {
        Assert.Equal(expected, Roles.CanManageMember(actor, target));
        Assert.Equal(actor == Roles.Owner, Roles.AssignableBy(actor).Contains(Roles.Owner));
    }

    private static DateOnly? Day(int? daysFromToday) => daysFromToday is { } days ? _today.AddDays(days) : null;

    private sealed record Schedule(decimal Progress, DateOnly? StartDate, DateOnly? EndDate, DateTime? ArchivedUtc) : IProjectSchedule;
}
