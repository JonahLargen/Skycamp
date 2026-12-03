using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Data.Notifications;
using Skycamp.ApiService.IntegrationTests.Infrastructure;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Skycamp.ApiService.IntegrationTests;

public sealed class NotificationTests(ApiFixture fixture) : ApiTest(fixture)
{
    [Fact]
    public async Task List_contains_only_the_callers_notifications_latest_first()
    {
        await SeedAsync(Actor.Member, 7);
        await SeedAsync(Actor.Viewer, 3);

        var whole = await GetListAsync("?limit=100");

        Assert.Equal(Enumerable.Range(0, 7).Reverse().Select(i => $"Member {i}"), whole.Subjects);
        Assert.Null(whole.Next);
    }

    [Theory]
    [InlineData("")]
    [InlineData("&unreadOnly=true")]
    public async Task Pages_join_into_the_whole_list(string filter)
    {
        await SeedAsync(Actor.Member, 11);
        await ExecuteSqlAsync("UPDATE notifications.Notifications SET ReadUtc = SYSUTCDATETIME() WHERE Subject LIKE '%[13579]'");
        var whole = await GetListAsync($"?limit=100{filter}");
        var pages = new List<string>();
        string? cursor = null;

        do
        {
            var page = await GetListAsync($"?limit=3{filter}{(cursor is null ? "" : $"&cursor={cursor}")}");
            pages.AddRange(page.Subjects);
            cursor = page.Next;
        }
        while (cursor is not null);

        Assert.Equal(whole.Subjects, pages);
    }

    [Fact]
    public async Task Cursor_of_another_user_or_filter_is_refused()
    {
        await SeedAsync(Actor.Member, 5);
        var cursor = (await GetListAsync("?limit=2")).Next;

        foreach (var (actor, query) in new[] { (Actor.Viewer, ""), (Actor.Member, "&unreadOnly=true") })
        {
            var response = await SendAsync(actor, HttpMethod.Get, $"/notifications?cursor={cursor}{query}");
            await AssertStatusAsync(HttpStatusCode.BadRequest, response);
            await AssertProblemAsync(response, "cursor-invalid");
        }
    }

    [Fact]
    public async Task Reading_lowers_the_unread_count()
    {
        var ids = await SeedAsync(Actor.Member, 4);
        await SeedAsync(Actor.Viewer, 2);
        Assert.Equal(4, await CountUnreadAsync(Actor.Member));

        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Member, HttpMethod.Post, $"/notifications/{ids[0]}/read"));
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Member, HttpMethod.Post, $"/notifications/{ids[0]}/read"));
        Assert.Equal(3, await CountUnreadAsync(Actor.Member));

        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Member, HttpMethod.Post, "/notifications/read-all"));
        Assert.Equal(0, await CountUnreadAsync(Actor.Member));
        Assert.Empty((await GetListAsync("?unreadOnly=true")).Subjects);
        Assert.Equal(2, await CountUnreadAsync(Actor.Viewer));
    }

    [Fact]
    public async Task Reading_again_keeps_the_time_of_the_first_read()
    {
        var id = (await SeedAsync(Actor.Member, 1))[0];
        await SendAsync(Actor.Member, HttpMethod.Post, $"/notifications/{id}/read");
        var first = await ReadTimeAsync(id);

        await SendAsync(Actor.Member, HttpMethod.Post, $"/notifications/{id}/read");
        await SendAsync(Actor.Member, HttpMethod.Post, "/notifications/read-all");

        Assert.Equal(first, await ReadTimeAsync(id));
    }

    [Fact]
    public async Task Preferences_start_enabled_and_are_replaced()
    {
        var initial = await GetJsonAsync(Actor.Member, "/notifications/preferences");
        Assert.Equal(JsonValueKind.Null, initial.GetProperty("timeZoneId").ValueKind);
        Assert.Empty(DisabledTypes(initial));

        await UpdatePreferencesAsync("Pacific/Auckland", "TodoDueSoon", "RoleChanged");
        var changed = await GetJsonAsync(Actor.Member, "/notifications/preferences");
        Assert.Equal("Pacific/Auckland", changed.GetProperty("timeZoneId").GetString());
        Assert.Equal(["RoleChanged", "TodoDueSoon"], DisabledTypes(changed).Order());

        await UpdatePreferencesAsync(timeZoneId: null, "ProjectArchived");
        var replaced = await GetJsonAsync(Actor.Member, "/notifications/preferences");
        Assert.Equal(JsonValueKind.Null, replaced.GetProperty("timeZoneId").ValueKind);
        Assert.Equal(["ProjectArchived"], DisabledTypes(replaced));
        Assert.Empty(DisabledTypes(await GetJsonAsync(Actor.Viewer, "/notifications/preferences")));
    }

    [Theory]
    [InlineData("\"Everything\"")]
    [InlineData("99")]
    [InlineData("null")]
    public async Task Unknown_types_are_rejected(string type)
    {
        var response = await SendAsync(
            Actor.Member, HttpMethod.Put, "/notifications/preferences", JsonNode.Parse($"{{ \"disabledTypes\": [{type}] }}"));

        await AssertStatusAsync(HttpStatusCode.BadRequest, response);
        await AssertProblemAsync(response, "validation-failed");
    }

    private async Task UpdatePreferencesAsync(string? timeZoneId, params string[] disabledTypes) =>
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Member, HttpMethod.Put, "/notifications/preferences", new { timeZoneId, disabledTypes }));

    private static List<string> DisabledTypes(JsonElement preferences) =>
        [.. preferences.GetProperty("types").EnumerateArray().Where(t => !t.GetProperty("isEnabled").GetBoolean()).Select(t => t.GetProperty("type").GetString()!)];

    private async Task<int> CountUnreadAsync(Actor actor) => (await GetJsonAsync(actor, "/notifications/unread-count")).GetProperty("count").GetInt32();

    private async Task<(List<string> Subjects, string? Next)> GetListAsync(string query)
    {
        var json = await GetJsonAsync(Actor.Member, $"/notifications{query}");

        return ([.. json.GetProperty("notifications").EnumerateArray().Select(n => n.GetProperty("subject").GetString()!)], json.GetProperty("nextCursor").GetString());
    }

    private async Task<DateTime?> ReadTimeAsync(Guid id)
    {
        await using var db = Fixture.CreateDbContext();

        return await db.Notifications.Where(n => n.Id == id).Select(n => n.ReadUtc).SingleAsync(Ct);
    }

    // Saved one by one so that the ids, which break ties between times, follow the same order.
    private async Task<List<Guid>> SeedAsync(Actor actor, int count)
    {
        var ids = new List<Guid>();
        await using var db = Fixture.CreateDbContext();

        for (var i = 0; i < count; i++)
        {
            var notification = new Notification
            {
                UserId = World.UserId(actor),
                Type = NotificationType.TodoAssigned,
                Source = $"test:{i}",
                Subject = $"{actor} {i}",
                CreatedUtc = new DateTime(2030, 1, 1, 0, i / 2, 0, DateTimeKind.Utc)
            };
            db.Notifications.Add(notification);
            await db.SaveChangesAsync(Ct);
            ids.Add(notification.Id);
        }

        return ids;
    }
}
