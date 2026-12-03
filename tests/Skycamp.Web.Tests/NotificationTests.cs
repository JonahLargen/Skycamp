using Microsoft.Extensions.DependencyInjection;
using Skycamp.Web.Api.Notifications;
using Skycamp.Web.Components.Notifications;
using Skycamp.Web.Services;
using Skycamp.Web.Tests.Support;
using System.Globalization;
using System.Net;

namespace Skycamp.Web.Tests;

public sealed class NotificationTests : ComponentTest
{
    private static readonly Guid _id = Guid.Parse("7f0d1c00-0000-4000-8000-000000000041");

    private NotificationCenter Center => Services.GetRequiredService<NotificationCenter>();

    [Theory]
    [InlineData("TodoAssigned", null, "Bob assigned you “Paint”")]
    [InlineData("TodoDueSoon", "2026-12-04", "“Paint” is due tomorrow")]
    [InlineData("TodoDueSoon", "2026-12-20", "“Paint” is due Dec 20")]
    [InlineData("TodoDueSoon", "not a date", "“Paint” is due soon")]
    [InlineData("Mentioned", null, "Bob mentioned you on “Paint”")]
    [InlineData("RoleChanged", "Admin", "Bob made you Admin of Paint")]
    [InlineData("ProjectArchived", null, "Bob archived Paint")]
    [InlineData("SomethingNew", null, "Paint")]
    public void Notifications_read_as_sentences(string type, string? detail, string expected)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        Assert.Equal(expected, NotificationText.Describe(Item() with { Type = type, Detail = detail }, Today));
    }

    [Fact]
    public void Notifications_link_to_what_they_are_about()
    {
        Assert.Equal($"/projects/{_id}/todos?todo={_id}", NotificationText.Link(Item() with { ProjectId = _id, TodoId = _id, WorkspaceId = _id }));
        Assert.Equal($"/projects/{_id}", NotificationText.Link(Item() with { ProjectId = _id, WorkspaceId = _id }));
        Assert.Equal($"/workspaces/{_id}/members", NotificationText.Link(Item() with { WorkspaceId = _id }));
        Assert.Null(NotificationText.Link(Item()));
    }

    [Fact]
    public async Task Reading_a_notification_lowers_the_count_once()
    {
        OnList();
        await Center.LoadAsync();

        await Center.MarkReadAsync(Center.Items![0]);
        await Center.MarkReadAsync(Center.Items![0]);

        Assert.Equal(0, Center.UnreadCount);
        Assert.Single(Api.Requests, r => r.Path == $"/notifications/{_id}/read/v1");
    }

    [Fact]
    public async Task Failed_mark_all_keeps_the_count()
    {
        OnList();
        await Center.LoadAsync();
        Api.On(HttpMethod.Post, "/notifications/read-all/v1", _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        var result = await Center.MarkAllReadAsync();

        Assert.False(result.IsSuccess);
        Assert.Equal(1, Center.UnreadCount);
    }

    private static NotificationItem Item() => new() { Id = _id, Type = "TodoAssigned", ActorDisplayName = "Bob", Subject = "Paint" };

    private void OnList()
    {
        Api.On(HttpMethod.Get, "/notifications/v1", new { notifications = new[] { new { id = _id, type = "TodoAssigned", subject = "Paint" } } });
        Api.On(HttpMethod.Get, "/notifications/unread-count/v1", new { count = 1 });
        Api.On(HttpMethod.Post, $"/notifications/{_id}/read/v1", _ => new HttpResponseMessage(HttpStatusCode.NoContent));
    }
}
