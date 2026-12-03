using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.IntegrationTests.Infrastructure;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Skycamp.ApiService.IntegrationTests;

public sealed class CommentTests(ApiFixture fixture) : ApiTest(fixture)
{
    private string CommentsUrl => $"{TodoUrl}/comments";

    private string CommentUrl => $"/todomanagement/comments/{World.CommentId}";

    [Fact]
    public async Task Comment_is_listed_with_safe_html_and_mentions()
    {
        var id = await CreateAsync(Actor.Member, $" **Hi** @{{{World.UserId(Actor.Viewer)}}}\r\n<script>alert(1)</script> ");

        var comment = (await GetAsync()).Single(c => c.Id == id);

        Assert.Equal((World.UserId(Actor.Member), "The Member"), (comment.AuthorId, comment.AuthorDisplayName));
        Assert.Equal($"**Hi** @{{{World.UserId(Actor.Viewer)}}}\n<script>alert(1)</script>", comment.Body);
        Assert.Equal("<strong>Hi</strong> <span class=\"mention\">@The Viewer</span><br>&lt;script&gt;alert(1)&lt;/script&gt;", comment.BodyHtml);
        Assert.Equal([World.UserId(Actor.Viewer)], comment.Mentions.Select(m => m.UserId));
        Assert.Null(comment.EditedUtc);
        Assert.False(comment.IsDeleted);
    }

    [Theory]
    [InlineData("user-Colleague")]
    [InlineData("user-Outsider")]
    [InlineData("nobody")]
    public async Task Only_members_can_be_mentioned(string userId)
    {
        var before = await GetDatabaseStateAsync();
        var body = new { body = $"@{{{World.UserId(Actor.Owner)}}} @{{{userId}}}" };

        foreach (var response in new[]
        {
            await SendAsync(Actor.Member, HttpMethod.Post, CommentsUrl, body),
            await SendAsync(Actor.Member, HttpMethod.Put, CommentUrl, body)
        })
        {
            await AssertStatusAsync(HttpStatusCode.BadRequest, response);
            await AssertProblemAsync(response, "comment-mention-not-member");
        }

        Assert.Equal(before, await GetDatabaseStateAsync());
    }

    [Fact]
    public async Task Edit_replaces_text_and_mentions()
    {
        var id = await CreateAsync(Actor.Member, $"@{{{World.UserId(Actor.Viewer)}}} @{{{World.UserId(Actor.Admin)}}}");

        await EditAsync(HttpStatusCode.OK, id, $"@{{{World.UserId(Actor.Admin)}}} @{{{World.UserId(Actor.Owner)}}}");

        var comment = (await GetAsync()).Single(c => c.Id == id);
        Assert.NotNull(comment.EditedUtc);
        Assert.Equal(new[] { World.UserId(Actor.Admin), World.UserId(Actor.Owner) }, comment.Mentions.Select(m => m.UserId).Order());
    }

    [Fact]
    public async Task Mention_of_a_former_member_can_stay()
    {
        var viewer = World.UserId(Actor.Viewer);
        var id = await CreateAsync(Actor.Member, $"@{{{viewer}}}");
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Owner, HttpMethod.Delete, $"{ProjectUrl}/users/{viewer}"));

        await EditAsync(HttpStatusCode.OK, id, $"@{{{viewer}}} thanks");

        Assert.Equal([viewer], (await GetAsync(Actor.Owner)).Single(c => c.Id == id).Mentions.Select(m => m.UserId));
    }

    [Fact]
    public async Task Unchanged_text_is_no_edit()
    {
        await EditAsync(HttpStatusCode.OK, World.CommentId, " Ready ");

        Assert.Null((await GetAsync()).Single().EditedUtc);
        Assert.Empty(await GetOutboxAsync());
    }

    [Fact]
    public async Task Comment_can_be_edited_for_a_limited_time_and_deleted_afterwards()
    {
        await ExecuteSqlAsync("UPDATE projectmgmt.TodoComments SET CreatedUtc = DATEADD(minute, -14, SYSUTCDATETIME())");
        await EditAsync(HttpStatusCode.OK, World.CommentId, "In time");
        Assert.True((await GetAsync()).Single().EditableUntilUtc > DateTime.UtcNow);

        await ExecuteSqlAsync("UPDATE projectmgmt.TodoComments SET CreatedUtc = DATEADD(minute, -16, SYSUTCDATETIME())");
        await AssertProblemAsync(await EditAsync(HttpStatusCode.Conflict, World.CommentId, "Too late"), "comment-edit-expired");

        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Member, HttpMethod.Delete, CommentUrl));
    }

    [Fact]
    public async Task Admin_can_delete_but_not_edit_comments_of_others()
    {
        var edit = await SendAsync(Actor.Admin, HttpMethod.Put, CommentUrl, new { body = "Changed" });
        await AssertStatusAsync(HttpStatusCode.Forbidden, edit);
        await AssertProblemAsync(edit, "comment-not-author");

        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Admin, HttpMethod.Delete, CommentUrl));
    }

    [Fact]
    public async Task Member_cannot_delete_comments_of_others()
    {
        var id = await CreateAsync(Actor.Admin, "Keep");

        var response = await SendAsync(Actor.Member, HttpMethod.Delete, $"/todomanagement/comments/{id}");

        await AssertStatusAsync(HttpStatusCode.Forbidden, response);
    }

    [Fact]
    public async Task Deleted_comment_leaves_a_placeholder_without_text()
    {
        var id = await CreateAsync(Actor.Member, $"secret @{{{World.UserId(Actor.Viewer)}}}");
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Member, HttpMethod.Delete, $"/todomanagement/comments/{id}"));

        var comment = (await GetAsync()).Single(c => c.Id == id);
        Assert.True(comment.IsDeleted);
        Assert.Equal(("", ""), (comment.Body, comment.BodyHtml));
        Assert.Empty(comment.Mentions);

        foreach (var method in new[] { HttpMethod.Put, HttpMethod.Delete })
        {
            await AssertStatusAsync(
                HttpStatusCode.NotFound, await SendAsync(Actor.Member, method, $"/todomanagement/comments/{id}", method == HttpMethod.Put ? new { body = "x" } : null));
        }

        Assert.All(await GetOutboxAsync(), m => Assert.DoesNotContain("secret", m.Payload));
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task Writes_need_the_current_version(string method)
    {
        var version = (await GetAsync()).Single().Version;
        object? body = method == "PUT" ? new { body = "Changed" } : null;
        Task<HttpResponseMessage> WriteAsync(string? ifMatch) => SendAsync(Actor.Member, new HttpMethod(method), CommentUrl, body, ("If-Match", ifMatch));

        await AssertStatusAsync(HttpStatusCode.PreconditionRequired, await WriteAsync(null));

        Fixture.Factory.Interference.BeforeNextSave("UPDATE projectmgmt.TodoComments SET Body = 'Written by someone else'");
        await AssertStatusAsync(HttpStatusCode.PreconditionFailed, await WriteAsync($"\"{version}\""));
        await AssertStatusAsync(HttpStatusCode.PreconditionFailed, await WriteAsync($"\"{version}\""));

        await AssertStatusAsync(HttpStatusCode.OK, await WriteAsync($"\"{(await GetAsync()).Single().Version}\""));
    }

    [Fact]
    public async Task Pages_join_into_the_whole_list_oldest_first()
    {
        for (var i = 0; i < 9; i++)
        {
            await CreateAsync(Actor.Member, $"{i}");
        }

        var whole = await GetAsync();
        var paged = new List<Guid>();
        string? cursor = null;

        do
        {
            var page = await GetJsonAsync(Actor.Viewer, $"{CommentsUrl}?limit=4{(cursor is null ? "" : $"&cursor={cursor}")}");
            paged.AddRange(Read(page).Select(c => c.Id));
            cursor = page.GetProperty("nextCursor").GetString();
        }
        while (cursor is not null);

        Assert.Equal(["Ready", "0", "1", "2", "3", "4", "5", "6", "7", "8"], whole.Select(c => c.Body));
        Assert.Equal(whole.Select(c => c.Id), paged);
    }

    [Fact]
    public async Task Comments_go_with_their_todo_and_project()
    {
        await CreateAsync(Actor.Member, $"@{{{World.UserId(Actor.Viewer)}}}");
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Member, HttpMethod.Delete, TodoUrl));
        await using var db = Fixture.CreateDbContext();
        Assert.False(await db.TodoComments.AnyAsync(c => c.TodoId == World.TodoId, Ct));
        Assert.False(await db.TodoCommentMentions.AnyAsync(Ct));

        await ResetAsync();
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Owner, HttpMethod.Delete, ProjectUrl));
        await AssertStatusAsync(HttpStatusCode.OK, await SendAsync(Actor.Owner, HttpMethod.Delete, WorkspaceUrl));
        Assert.Equal([World.ForeignCommentId], await db.TodoComments.Select(c => c.Id).ToListAsync(Ct));
    }

    private async Task<Guid> CreateAsync(Actor actor, string body)
    {
        var response = await SendAsync(actor, HttpMethod.Post, CommentsUrl, new { body });
        await AssertStatusAsync(HttpStatusCode.OK, response);

        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
    }

    private async Task<HttpResponseMessage> EditAsync(HttpStatusCode expected, Guid id, string body)
    {
        var response = await SendAsync(Actor.Member, HttpMethod.Put, $"/todomanagement/comments/{id}", new { body });
        await AssertStatusAsync(expected, response);

        return response;
    }

    private async Task<List<Comment>> GetAsync(Actor actor = Actor.Member) => Read(await GetJsonAsync(actor, CommentsUrl));

    private static List<Comment> Read(JsonElement page) => page.GetProperty("comments").Deserialize<List<Comment>>(JsonSerializerOptions.Web)!;

    private sealed record Comment(
        Guid Id,
        string Version,
        string AuthorId,
        string? AuthorDisplayName,
        string Body,
        string BodyHtml,
        DateTime? EditedUtc,
        DateTime EditableUntilUtc,
        bool IsDeleted,
        List<Mention> Mentions);

    private sealed record Mention(string UserId, string? DisplayName);
}
